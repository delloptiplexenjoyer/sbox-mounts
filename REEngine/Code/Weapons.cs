using System;
using System.Collections.Generic;
using Sandbox;
using Sandbox.Mounting;

namespace REEngine
{
	internal sealed class WeaponLoader : ResourceLoader<ReMount>
	{
		internal enum Style { None, Close, Standard, Rapid, Burst }
		readonly string modelPath, title;
		readonly Func<ReMesh> read;
		readonly Style style;
		PrefabFile prefab;

		WeaponLoader( string path, string title, Func<ReMesh> read, Style style )
		{
			modelPath = path;
			this.title = title;
			this.read = read;
			this.style = style;
			Tags.Add( "weapon" );
		}

		internal static Style Classify( string name )
		{
			if ( name == null || name.Length > 48 || !name.StartsWith( "wp", StringComparison.OrdinalIgnoreCase ) )
				return Style.None;
			int split = name.IndexOf( '_' );
			if ( split < 5 || split > 10 ) return Style.None;
			for ( int i = 2; i < split; ++i )
				if ( name[i] < '0' || name[i] > '9' ) return Style.None;

			return name.Substring( split + 1 ).ToLowerInvariant() switch
			{
				"knife" or "miaknife" or "chrisknife" or "nailknife" or "axe" or "fireaxe" or
					"chainsaw" or "shovel" or "scissors" => Style.Close,
				"handgun" or "miahandgun" or "chrishandgun" or "magnum" or "staplegun" or
					"hyperblaster" or "blueblaster" or "redblaster" => Style.Standard,
				"machinegun" or "submachinegun" or "assaultrifle" => Style.Rapid,
				"shotgun" or "pumpshotgun" or "chrisshotgun" => Style.Burst,
				_ => Style.None
			};
		}

		internal static void Register( MountContext context,
			IEnumerable<(ulong hash, string name, string path, Func<ReMesh> read)> candidates )
		{
			var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			foreach ( var (hash, name, path, read) in candidates )
			{
				var style = Classify( name );
				if ( style == Style.None || !seen.Add( name ) ) continue;
				int split = name.IndexOf( '_' );
				string title = char.ToUpperInvariant( name[split + 1] ) + name.Substring( split + 2 )
					+ " " + name.Substring( 2, split - 2 );
				context.Add( ResourceType.PrefabFile, $"entities/weapons/{name.ToLowerInvariant()}_{hash:x16}.prefab",
					new WeaponLoader( path, title, read, style ) );
			}
		}

		GameObject Template( GameObject root, string name, Vector3 offset )
		{
			var template = new GameObject( root, false, name );
			var body = new GameObject( template, true, "Body" );
			body.LocalPosition = offset;
			body.Components.Create<ModelRenderer>();
			body.Components.Create<ReEntityModel>().ModelPath = modelPath;
			return template;
		}

		protected override object Load()
		{
			if ( prefab != null && !prefab.IsError ) return prefab;
			var size = read().Max;
			bool close = style == Style.Close, burst = style == Style.Burst, rapid = style == Style.Rapid;
			var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
				.WithMetadata( "PreviewModel", modelPath ).WithMetadata( "Group", Host.Title );
			using ( builder.Scope() )
			{
				Game.ActiveScene.Enabled = false;
				var root = new GameObject( true, title );
				root.Tags.Add( "weapon" );
				root.Components.Create<ModelRenderer>();
				root.Components.Create<ReEntityModel>().ModelPath = modelPath;
				root.Components.Create<BoxCollider>().Scale = size * 2;
				root.Components.Create<Rigidbody>();
				var item = root.Components.Create<BaseCombatWeapon>();
				item.DisplayName = title;
				item.PreferredSlot = close ? 1 : 2;
				item.UsesAmmo = item.UsesClips = false;
				item.PrimaryAutomatic = rapid;
				item.PrimaryDelay = rapid ? 0.12f : burst ? 0.85f : close ? 0.55f : 0.35f;
				item.Ballistics = new BaseCombatWeapon.BallisticConfig
				{
					Pellets = burst ? 6 : 1, Damage = close ? 35 : burst ? 9 : rapid ? 10 : 22,
					Range = close ? 75 : 4096, Radius = close ? 8 : 0,
					SpreadBase = burst ? new Vector2( 0.06f, 0.06f ) : Vector2.Zero
				};
				item.ViewModelPrefab = Template( root, "View", new Vector3( 14 + size.x, -6, -5 ) );
				item.WorldModelPrefab = Template( root, "Held", Vector3.Zero );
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
