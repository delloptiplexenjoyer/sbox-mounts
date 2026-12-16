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
				context.Add( ResourceType.PrefabFile, $"maps/{pair.Key}.prefab", new MapLoader( pair.Key, pair.Value ) );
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

		internal static Vector3 MapOrigin( Vector3 min, Vector3 max, float previewMinZ ) =>
			new Vector3( (min.x + max.x) / 2, (min.y + max.y) / 2, min.z - previewMinZ );

		sealed class MapLoader : ResourceLoader<ReMount>
		{
			readonly List<Room> rooms;
			readonly string title;
			PrefabFile prefab;

			internal MapLoader( string section, List<Room> rooms )
			{
				this.rooms = rooms;
				title = "RE7 " + string.Join( " ", section.Split( '_' ).Select( word => char.ToUpperInvariant( word[0] ) + word.Substring( 1 ) ) );
				Tags.Add( "map" );
				Tags.Add( "item" );
			}

			protected override object Load()
			{
				if ( prefab != null && !prefab.IsError ) return prefab;
				var pieces = new List<(Room Room, Vector3 Center)>();
				Vector3 min = default, max = default;
				float previewMinZ = 0;
				foreach ( var room in rooms )
				{
					try
					{
						var mesh = room.Read();
						if ( pieces.Count == 0 ) previewMinZ = mesh.Min.z;
						var low = mesh.Center + mesh.Min;
						var high = mesh.Center + mesh.Max;
						min = pieces.Count == 0 ? low : Vector3.Min( min, low );
						max = pieces.Count == 0 ? high : Vector3.Max( max, high );
						pieces.Add( (room, mesh.Center) );
					}
					catch ( Exception ex ) when ( ex is IOException || ex is InvalidDataException )
					{
						Log.Warning( $"RE map skipped {room.RoomName}: {ex.Message}" );
					}
				}
				if ( pieces.Count == 0 ) return null;
				// Sandbox raises the prefab by the preview model’s negative minimum Z.
				var origin = MapOrigin( min, max, previewMinZ );
				var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
					.WithMetadata( "Group", Host.Title ).WithMetadata( "PreviewModel", pieces[0].Room.Path );
				using ( builder.Scope() )
				{
					Game.ActiveScene.Enabled = false;
					var root = new GameObject( true, title );
					foreach ( var piece in pieces )
					{
						var child = new GameObject( root, true, piece.Room.RoomName );
						child.LocalPosition = piece.Center - origin;
						child.Components.Create<ModelRenderer>();
						child.Components.Create<ModelCollider>();
						child.Components.Create<ReEntityModel>().ModelPath = piece.Room.Path;
					}
				}
				return prefab = builder.Create();
			}

			protected override void Shutdown()
			{
				if ( prefab != null ) PrefabBuilder.Destroy( prefab );
				prefab = null;
			}
		}
	}
}
