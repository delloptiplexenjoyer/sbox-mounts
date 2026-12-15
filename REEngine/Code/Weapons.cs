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

		GameObject Template( GameObject root, string name, Vector3 offset, float extent )
		{
			var template = new GameObject( root, false, name );
			var body = new GameObject( template, true, "Body" );
			body.LocalPosition = offset;
			// RE meshes face -X. Only turn the visual child, keeping camera space intact.
			body.LocalRotation = Rotation.FromYaw( 180 );
			var visual = template.Components.Create<ReHeldModel>();
			visual.Renderer = body.Components.Create<SkinnedModelRenderer>();
			visual.RestPosition = offset;
			visual.Close = style == Style.Close;
			var tip = new GameObject( template, true, "Effect" );
			tip.LocalPosition = offset + Vector3.Forward * extent;
			visual.MuzzleGameObject = tip;
			if ( !visual.Close )
			{
				var flash = tip.Components.Create<PointLight>();
				flash.Radius = 75;
				flash.LightColor = new Color( 1, 0.65f, 0.25f ) * 3;
				flash.Enabled = false;
				visual.Flash = flash;
			}
			body.Components.Create<ReEntityModel>().ModelPath = modelPath;
			return template;
		}

		protected override object Load()
		{
			if ( prefab != null && !prefab.IsError ) return prefab;
			var size = read().Max;
			bool close = style == Style.Close;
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
				var item = root.Components.Create<ReWeapon>();
				item.DisplayName = title;
				item.PreferredSlot = close ? 1 : 2;
				item.Profile = (int)style;
				item.Configure();
				item.ViewModelPrefab = Template( root, "View", new Vector3( 12 + size.x, -6, -5 ), size.x );
				item.WorldModelPrefab = Template( root, "Held", Vector3.Forward * (size.x * 0.45f), size.x );
			}
			return prefab = builder.Create();
		}

		protected override void Shutdown()
		{
			if ( prefab != null ) PrefabBuilder.Destroy( prefab );
			prefab = null;
		}
	}

	public sealed class ReHeldModel : BaseWeaponModel
	{
		[Property] public Vector3 RestPosition { get; set; }
		[Property] public bool Close { get; set; }
		[Property] public PointLight Flash { get; set; }
		float remaining;

		public override void OnAttack( Vector3? position, Vector3? origin )
		{
			remaining = Close ? 0.28f : 0.11f;
			if ( Flash.IsValid() ) Flash.Enabled = true;
		}

		protected override void OnUpdate()
		{
			if ( remaining <= 0 ) return;
			remaining = Math.Max( 0, remaining - Time.Delta );
			if ( Flash.IsValid() && remaining < 0.07f ) Flash.Enabled = false;
			if ( !Renderer.IsValid() ) return;
			float amount = Close ? 5 * MathF.Sin( remaining / 0.28f * MathF.PI ) : -1.4f * remaining / 0.11f;
			Renderer.GameObject.LocalPosition = RestPosition + Vector3.Forward * amount;
		}
	}

	public sealed class ReWeapon : BaseCombatWeapon
	{
		bool reported;

		[Property] public int Profile { get; set; }

		internal void Configure()
		{
			var style = (WeaponLoader.Style)Profile;
			bool close = style == WeaponLoader.Style.Close;
			bool burst = style == WeaponLoader.Style.Burst;
			bool rapid = style == WeaponLoader.Style.Rapid;
			UsesAmmo = UsesClips = false;
			PrimaryAutomatic = rapid;
			PrimaryDelay = rapid ? 0.12f : burst ? 0.85f : close ? 0.55f : 0.35f;
			Ballistics = new BallisticConfig
			{
				Pellets = burst ? 6 : 1, Damage = close ? 35 : burst ? 9 : rapid ? 10 : 22,
				Range = close ? 75 : 4096, Radius = close ? 8 : 0,
				SpreadBase = burst ? new Vector2( 0.06f, 0.06f ) : Vector2.Zero
			};
		}

		protected override void OnRemoved( BaseInventoryComponent inventory )
		{
			base.OnRemoved( inventory );
			GetComponent<ModelRenderer>( true ).Enabled = true;
			GetComponent<BoxCollider>( true ).Enabled = true;
		}

		protected override void OnEquipped()
		{
			// Rebuild the nested configuration on the live inventory clone.
			Configure();
			base.OnEquipped();
			// The pickup is a separate visual and must not obstruct the player's trace.
			GetComponent<ModelRenderer>( true ).Enabled = false;
			GetComponent<BoxCollider>( true ).Enabled = false;
		}

		protected override void OnShootEffects( ShotEffect effect )
		{
			base.OnShootEffects( effect );
			if ( reported || effect.NoEvents ) return;
			reported = true;
			Sandbox.Internal.GlobalSystemNamespace.Log.Info(
				$"RE Engine attack {DisplayName} hit={effect.Hit} target={effect.HitObject?.Name} damage={Ballistics.Damage}" );
		}
	}
}
