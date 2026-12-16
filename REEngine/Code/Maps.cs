using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sandbox;
using Sandbox.Mounting;

namespace REEngine
{
	public abstract partial class ReMount
	{
		internal virtual string MapSection( string name ) => null;
		internal virtual (string Room, Vector3 Position)? MapStart( string section ) => null;

		void RegisterMaps( MountContext context, EntityNames names, Dictionary<ulong, ModelLoader> models )
		{
			var sections = new Dictionary<string, List<Room>>();
			foreach ( var pair in names.Environments.OrderBy( x => x.Key ) )
			{
				if ( !models.TryGetValue( pair.Key, out var model ) ) continue;
				var section = MapSection( pair.Value.ToLowerInvariant() );
				if ( section == null ) continue;
				if ( !sections.TryGetValue( section, out var rooms ) )
					sections[section] = rooms = new List<Room>();
				var room = new Room( model, pair.Value );
				context.Add( ResourceType.Model, $"maps/geometry/{pair.Key:x16}.vmdl", room );
				rooms.Add( room );
			}
			foreach ( var pair in sections )
			{
				var start = MapStart( pair.Key );
				if ( start == null || !pair.Value.Any( r => r.RoomName == start.Value.Room ) ) continue;
				context.Add( ResourceType.Scene, $"maps/{pair.Key}.scene", new MapLoader( pair.Key, pair.Value, start.Value ) );
			}
		}

		// Map collision must leave doorways and interiors open. Keep ordinary prop
		// models on their existing inexpensive box collision path.
		sealed class Room : ResourceLoader<ReMount>
		{
			readonly ModelLoader source;
			internal readonly string RoomName;
			internal Room( ModelLoader model, string name )
			{
				source = model;
				RoomName = name;
				Flags = ResourceFlags.DeveloperOnly | ResourceFlags.NeverRagdoll;
			}

			internal ReMesh Read() => source.ReadMesh();

			protected override object Load()
			{
				try { return Read().Build( source.Resolve, Host.BindColor, true ); }
				catch ( Exception ex ) when ( ex is IOException || ex is InvalidDataException )
				{
					Log.Warning( $"RE map mesh {RoomName}: {ex.Message}" );
					return null;
				}
			}
		}

		sealed class MapLoader : SceneLoader<ReMount>
		{
			readonly List<Room> rooms;
			readonly (string Room, Vector3 Position) start;
			public override string Title { get; }

			internal MapLoader( string section, List<Room> rooms, (string Room, Vector3 Position) start )
			{
				this.rooms = rooms;
				this.start = start;
				Title = "RE7 " + string.Join( " ", section.Split( '_' ).Select( word => char.ToUpperInvariant( word[0] ) + word.Substring( 1 ) ) );
			}

			protected override void BuildScene()
			{
				foreach ( var room in rooms )
				{
					Vector3 center;
					try { center = room.Read().Center; }
					catch ( Exception ex ) when ( ex is IOException || ex is InvalidDataException )
					{
						if ( room.RoomName == start.Room ) throw;
						Log.Warning( $"RE map skipped {room.RoomName}: {ex.Message}" );
						continue;
					}

					// Scene files serialize procedural models without their mount URL.
					// Resolve each room on startup and restore its original chapter pivot.
					var piece = new GameObject( true, room.RoomName );
					piece.LocalPosition = center;
					piece.Components.Create<ModelRenderer>();
					piece.Components.Create<ModelCollider>();
					piece.Components.Create<ReEntityModel>().ModelPath = room.Path;
				}

				var spawn = new GameObject( true, "Player start" );
				spawn.LocalPosition = start.Position;
				spawn.Components.Create<SpawnPoint>();
				var light = new GameObject( true, "Ambient light" );
				light.Components.Create<AmbientLight>().Color = new Color( 0.65f, 0.63f, 0.60f );
			}
		}
	}
}
