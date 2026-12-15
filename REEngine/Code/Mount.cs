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
		internal virtual Vector3 SupportOffset( string name ) => Vector3.Zero;
		internal virtual (string Clip, Vector3 Pivot)? HandProfile( string name ) => null;
		readonly List<string> rigPaths = new();
		readonly List<string> jointPaths = new();
		readonly Dictionary<string, HandClip> handClips = new( StringComparer.OrdinalIgnoreCase );
		readonly Dictionary<string, ReMotion> motions = new( StringComparer.OrdinalIgnoreCase );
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
			var shared = new Materials();
			var names = new EntityNames();
			var visible = new Dictionary<ulong, ModelLoader>();
			int count = Register( context, chunks, "", shared, visible, names );
			foreach ( var path in dlc.OrderBy( p => p, StringComparer.OrdinalIgnoreCase ) )
				count += Register( context, new[] { path }, System.IO.Path.GetFileNameWithoutExtension( path ) + "/", new Materials( shared ), visible, names );
			var candidates = visible.OrderBy( p => p.Value.Path.Contains( "/re_dlc_" ) ).ThenBy( p => p.Value.Label.StartsWith( "shmat_" ) ).ThenBy( p => p.Key )
				.Select( p => (p.Key, names.Find( p.Key, p.Value.Label ), p.Value.Path, (Func<ReMesh>)p.Value.ReadMesh) ).ToArray();
			EntityLoader.Register( context, candidates );
			var right = candidates.FirstOrDefault( c => c.Item2 == "pl0010" );
			var left = candidates.FirstOrDefault( c => c.Item2 == "pl0020" );
			if ( right.Item2 != null && left.Item2 != null && visible.TryGetValue( right.Key, out var r ) &&
				visible.TryGetValue( left.Key, out var l ) )
			{
				foreach ( var candidate in candidates )
				{
					if ( HandProfile( candidate.Item2 ) is not { } profile ||
						!handClips.TryGetValue( profile.Clip, out var clip ) ) continue;
					HandRig.Register( candidate.Path, new HandRig.Source
					{
						Clip = clip,
						Pivot = profile.Pivot,
						SupportOffset = SupportOffset( candidate.Item2 ),
						Build = side =>
						{
							var loader = side == "R" ? r : l;
							var mesh = loader.ReadMesh();
							var skin = new ReMesh.HandSkin( mesh, clip, side );
							skin.Apply( clip.Poses[0], clip.Poses[0][clip.Anchor].Translation );
							skin.Buffer = new Mesh();
							return (skin, mesh.Build( loader.Resolve, BindColor, skin.Buffer ));
						}
					} );
					rigPaths.Add( candidate.Path );
				}
			}
			var pieces = new Dictionary<ulong, (ReMotion, string, string)>();
			foreach ( var candidate in candidates )
			{
				var name = candidate.Item2;
				if ( WeaponLoader.Classify( name ) == WeaponLoader.Style.None ||
					!motions.TryGetValue( name.Substring( 0, name.IndexOf( '_' ) ), out var motion ) ) continue;
				var source = visible[candidate.Key];
				var body = new PieceLoader( source, motion.Bone, false );
				var joint = new PieceLoader( source, motion.Bone, true );
				context.Add( ResourceType.Model, $"motion/{candidate.Key:x16}_body.vmdl", body );
				context.Add( ResourceType.Model, $"motion/{candidate.Key:x16}_joint.vmdl", joint );
				ReJointPlayback.Register( joint.Path, motion );
				jointPaths.Add( joint.Path );
				pieces[candidate.Key] = (motion, body.Path, joint.Path);
			}
			WeaponLoader.Register( context, candidates, hash => pieces.TryGetValue( hash, out var result ) ? result : default );
			foreach ( var pair in visible )
			{
				var model = pair.Value;
				CreatureLoader.Register( context, names.Find( pair.Key, model.Label ), pair.Key,
					model.Path, model.ReadMesh, model.ReadDirectory );
			}
			IsMounted = count > 0;
			return Task.CompletedTask;
		}

		int Register( MountContext context, IEnumerable<string> archives, string folder, Materials materials,
			Dictionary<ulong, ModelLoader> visible, EntityNames names )
		{
			var definitions = new Dictionary<ulong, byte[]>();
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
						definitions.Remove( entry.Hash );
						try
						{
							var header = entry.Read( stream, 56 );
							if ( HandClip.Candidate( header ) && entry.Length <= 524288 )
							{
								var hands = HandClip.Read( entry.Read( stream, (int)entry.Length ), out string key );
								if ( hands != null ) handClips.TryAdd( key, hands );
								continue;
							}
							if ( ReMotion.Candidate( header ) && entry.Length <= 524288 )
							{
								var motion = ReMotion.Read( entry.Read( stream, (int)entry.Length ), out var id );
								if ( motion != null && (!motions.TryGetValue( id, out var existing ) ||
									(existing.Equip == null && motion.Equip != null)) ) motions[id] = motion;
								continue;
							}
							if ( EntityNames.Supported( header ) && entry.Length <= 4 * 1024 * 1024 )
							{
								names.Read( entry.Read( stream, (int)entry.Length ) );
								continue;
							}
							if ( Materials.IsMdf( header ) && entry.Length <= 4 * 1024 * 1024 )
							{
								definitions[entry.Hash] = entry.Read( stream, (int)entry.Length );
								continue;
							}
							if ( ReMesh.Supported( header, entry.Length ) )
							{
								var prefix = entry.Read( stream, (int)Math.Min( entry.Length, 16384 ) );
								models[entry.Hash] = new ModelLoader( entry, ReMesh.Label( prefix ), materials );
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
				string path = $"{folder}textures/{hash.Substring( 0, 2 )}/{hash}.vtex";
				context.Add( ResourceType.Texture, path, pair.Value );
				materials.AddTexture( pair.Key, $"mount://{Ident}/{path}" );
			}
			foreach ( var definition in definitions.Values ) materials.AddMdf( definition );
			foreach ( var pair in models )
			{
				var loader = pair.Value;
				// DLC frequently repeats the base game's path hash. Preserve old mount URLs
				// for saved scenes while exposing only the first copy in the spawn menu.
				if ( visible.TryGetValue( pair.Key, out var primary ) )
				{
					primary.AddFallback( loader );
					loader.Flags |= ResourceFlags.DeveloperOnly;
				}
				else visible.Add( pair.Key, loader );
				context.Add( ResourceType.Model, $"{folder}models/{loader.Label}_{pair.Key:x16}.vmdl", loader );
			}
			return textures.Count + models.Count;
		}

		// Keep the generated GPU resources reachable for the whole mount session.
		// A preview scene can disappear while a spawned object still uses the same mesh.
		readonly Dictionary<string, (Texture Texture, Material Material)> colors = new();

		Material BindColor( string path )
		{
			lock ( colors )
			{
				if ( colors.TryGetValue( path, out var cached ) &&
					!cached.Texture.IsError && !cached.Material.IsError ) return cached.Material;
			}

			// Resource loads can re-enter mount code, so keep them outside the lock.
			var texture = Texture.Load( path, true );
			if ( texture == null || texture.IsError )
			{
				Log.Warning( $"RE Engine could not load color texture {path}" );
				return null;
			}
			var material = Material.Create( $"re_{Ident}_{System.IO.Path.GetFileNameWithoutExtension( path )}", "simple_color", true );
			if ( material == null || material.IsError ) return null;
			material.Attributes.Set( "NeedsLightProbe", true );
			material.Attributes.Set( "UsesBakedLightingFromProbe", true );
			if ( !material.Set( "g_tColor", texture ) )
			{
				Log.Warning( $"RE Engine could not bind {path} to g_tColor" );
				return null;
			}
			lock ( colors ) colors[path] = (texture, material);
			return material;
		}

		protected override void Shutdown()
		{
			foreach ( var path in jointPaths ) ReJointPlayback.Forget( path );
			jointPaths.Clear();
			motions.Clear();
			foreach ( var path in rigPaths ) HandRig.Forget( path );
			rigPaths.Clear();
			handClips.Clear();
			lock ( colors ) colors.Clear();
			base.Shutdown();
		}

		sealed class PieceLoader : ResourceLoader<ReMount>
		{
			readonly ModelLoader source;
			readonly string bone;
			readonly bool moving;

			public PieceLoader( ModelLoader source, string bone, bool moving )
			{
				this.source = source;
				this.bone = bone;
				this.moving = moving;
				Flags = ResourceFlags.DeveloperOnly | ResourceFlags.NeverRagdoll;
			}

			protected override object Load()
			{
				var mesh = source.ReadMesh();
				return mesh.SelectRigid( bone, moving ) ? mesh.Build( source.Resolve, Host.BindColor ) : null;
			}
		}

		sealed class ModelLoader : ResourceLoader<ReMount>
		{
			readonly PakEntry entry;
			public readonly string Label;
			readonly Materials materials;
			readonly List<Materials> alternatives = new();

			public void AddFallback( ModelLoader duplicate )
			{
				alternatives.Add( duplicate.materials );
			}

			internal string Resolve( string name, ICollection<string> names )
			{
				var path = materials.Match( name, names );
				if ( path != null ) return path;
				foreach ( var other in alternatives )
				{
					path = other.Match( name, names );
					if ( path != null ) return path;
				}
				return null;
			}

			public ModelLoader( PakEntry entry, string label, Materials materials )
			{
				this.entry = entry;
				Label = label;
				this.materials = materials;
				Flags = ResourceFlags.NeverRagdoll;
			}

			internal byte[] ReadDirectory()
			{
				try
				{
					using var stream = Host.files.OpenRead( entry.Archive );
					return stream == null ? null : entry.Read( stream, (int)Math.Min( entry.Length, 512 * 1024 ) );
				}
				catch ( Exception ex ) when ( ex is IOException || ex is InvalidDataException )
				{
					Log.Warning( $"Cannot inspect NPC candidate {entry.Hash:x16}: {ex.Message}" );
					return null;
				}
			}

			internal ReMesh ReadMesh()
			{
				using var stream = Host.files.OpenRead( entry.Archive );
				if ( stream == null ) throw new IOException( $"Missing {entry.Archive}" );
				return new ReMesh( entry.Read( stream, (int)entry.Length ) );
			}

			protected override object Load()
			{
				try
				{
					return ReadMesh().Build( Resolve, Host.BindColor );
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
					.WithName( Path ).WithData<byte>( data.AsSpan( tex.Offset, tex.Size ) ).Finish();
			}
		}
	}
}
