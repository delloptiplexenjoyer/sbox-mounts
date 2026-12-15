using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sandbox;
using Sandbox.Mounting;

namespace REEngine
{
	public abstract class ReMount : BaseGameMount
	{
		BaseFileSystem files;
		readonly List<string> dlc = new();

		protected override void Initialize( InitializeContext context )
		{
			dlc.Clear();
			IsInstalled = false;
			if ( SteamAppId is not long id || !context.IsAppInstalled( id ) ) return;
			files = context.GetFileSystem( id );
			if ( files == null || !files.FileExists( "re_chunk_000.pak" ) ) return;
			IsInstalled = true;

			if ( !files.DirectoryExists( "dlc" ) ) return;
			foreach ( var path in files.FindFile( "dlc", "re_dlc_stm_*.pak", false ) )
			{
				var name = System.IO.Path.GetFileNameWithoutExtension( path );
				if ( name.StartsWith( "re_dlc_stm_", StringComparison.OrdinalIgnoreCase ) &&
					long.TryParse( name.Substring( "re_dlc_stm_".Length ), out var app ) && context.IsDlcInstalled( app ) )
					dlc.Add( $"dlc/{name}.pak" );
			}
		}

		protected override Task Mount( MountContext context )
		{
			if ( !IsInstalled ) return Task.CompletedTask;
			var chunks = files.FindFile( "/", "re_chunk_*.pak", false )
				.OrderBy( p => p.Contains( ".patch_" ) )
				.ThenBy( p => p, StringComparer.OrdinalIgnoreCase );
			int count = Register( context, chunks, "" );
			foreach ( var path in dlc )
				count += Register( context, new[] { path }, System.IO.Path.GetFileNameWithoutExtension( path ) + "/" );
			IsMounted = count > 0;
			return Task.CompletedTask;
		}

		int Register( MountContext context, IEnumerable<string> archives, string folder )
		{
			var models = new Dictionary<ulong, ModelLoader>();
			var textures = new Dictionary<ulong, TexLoader>();
			foreach ( var path in archives )
			{
				try
				{
					using var stream = files.OpenRead( path );
					if ( stream == null ) continue;
					foreach ( var entry in PakEntry.Index( path, stream ) )
					{
						textures.Remove( entry.Hash );
						models.Remove( entry.Hash );
						try
						{
							var header = entry.Read( stream, 56 );
							if ( ReMesh.Supported( header, entry.Length ) )
							{
								var prefix = entry.Read( stream, (int)Math.Min( entry.Length, 16384 ) );
								models[entry.Hash] = new ModelLoader( entry, ReMesh.Label( prefix ) );
								continue;
							}
							var tex = Tex.Parse( header, entry.Length );
							if ( tex != null ) textures[entry.Hash] = new TexLoader( entry, tex );
						}
						catch ( InvalidDataException ) { /* Bad deflate stream. Continue with the next entry. */ }
					}
				}
				catch ( IOException ex ) { Log.Warning( $"Failed to index {path}: {ex.Message}" ); }
			}

			foreach ( var pair in textures )
			{
				string hash = pair.Key.ToString( "x16" );
				context.Add( ResourceType.Texture, $"{folder}textures/{hash.Substring( 0, 2 )}/{hash}.vtex", pair.Value );
			}
			foreach ( var pair in models )
			{
				var loader = pair.Value;
				context.Add( ResourceType.Model, $"{folder}models/{loader.Label}_{pair.Key:x16}.vmdl", loader );
			}
			return textures.Count + models.Count;
		}

		sealed class ModelLoader : ResourceLoader<ReMount>
		{
			readonly PakEntry entry;
			public readonly string Label;

			public ModelLoader( PakEntry entry, string label )
			{
				this.entry = entry;
				Label = label;
				Flags = ResourceFlags.NeverRagdoll;
			}

			protected override object Load()
			{
				try
				{
					using var stream = Host.files.OpenRead( entry.Archive );
					if ( stream == null ) return null;
					var data = entry.Read( stream, (int)entry.Length );
					return new ReMesh( data ).Build();
				}
				catch ( Exception ex ) when ( ex is IOException || ex is InvalidDataException )
				{
					Log.Warning( $"Cannot load model {entry.Hash:x16} in {entry.Archive}: {ex.Message}" );
					return null;
				}
			}
		}

		sealed class TexLoader : ResourceLoader<ReMount>
		{
			readonly PakEntry entry;
			readonly Tex tex;
			public TexLoader( PakEntry entry, Tex tex ) { this.entry = entry; this.tex = tex; }

			protected override object Load()
			{
				byte[] data;
				try
				{
					using var stream = Host.files.OpenRead( entry.Archive );
					if ( stream == null ) return null;
					data = entry.Read( stream, tex.Offset + tex.Size );
				}
				catch ( Exception ex ) when ( ex is IOException || ex is InvalidDataException )
				{
					Log.Warning( $"Cannot read {entry.Archive} entry {entry.Hash:x16}: {ex.Message}" );
					return null;
				}

				// The game may have been updated since the mount was indexed.
				var current = Tex.Parse( data, entry.Length );
				if ( current == null || current.Width != tex.Width || current.Height != tex.Height ||
					current.Offset != tex.Offset || current.Format != tex.Format ) return null;
				return Texture.Create( tex.Width, tex.Height, tex.Format )
					.WithData<byte>( data.AsSpan( tex.Offset, tex.Size ) ).Finish();
			}
		}
	}
}
