using System;
using System.Collections.Generic;
using Sandbox;
using Sandbox.Mounting;

namespace REEngine
{
	internal sealed class WeaponLoader : ResourceLoader<ReMount>
	{
		internal enum Style { None, Close, Standard, Rapid, Burst, Flame, Cannon, Staple, Red, Blue, Hyper, Heavy }
		readonly string modelPath, title;
		readonly Func<ReMesh> read;
		readonly Style style;
		string flamePath, acidPath;
		PrefabFile prefab;
		(ReMotion motion, string body, string joint) animation;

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
				"handgun" or "miahandgun" or "chrishandgun" => Style.Standard,
				"magnum" => Style.Heavy,
				"gasburner" => Style.Flame,
				"portablecannon" => Style.Cannon,
				"staplegun" => Style.Staple,
				"hyperblaster" => Style.Hyper,
				"blueblaster" => Style.Blue,
				"redblaster" => Style.Red,
				"machinegun" or "submachinegun" or "assaultrifle" => Style.Rapid,
				"shotgun" or "pumpshotgun" or "chrisshotgun" => Style.Burst,
				_ => Style.None
			};
		}

		internal static void Register( MountContext context,
			IEnumerable<(ulong hash, string name, string path, Func<ReMesh> read)> candidates,
			Func<ulong, (ReMotion, string, string)> animate )
		{
			string flame = null, acid = null;
			foreach ( var candidate in candidates )
			{
				if ( candidate.name?.EndsWith( "_FlameBullet", StringComparison.OrdinalIgnoreCase ) == true ) flame ??= candidate.path;
				if ( candidate.name?.EndsWith( "_AcidBullet", StringComparison.OrdinalIgnoreCase ) == true ) acid ??= candidate.path;
			}
			var seen = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			foreach ( var (hash, name, path, read) in candidates )
			{
				var style = Classify( name );
				if ( style == Style.None || !seen.Add( name ) ) continue;
				int split = name.IndexOf( '_' );
				string title = char.ToUpperInvariant( name[split + 1] ) + name.Substring( split + 2 )
					+ " " + name.Substring( 2, split - 2 );
				context.Add( ResourceType.PrefabFile, $"entities/weapons/{name.ToLowerInvariant()}_{hash:x16}.prefab",
					new WeaponLoader( path, title, read, style ) { animation = animate( hash ), flamePath = flame, acidPath = acid } );
			}
		}

		GameObject Template( GameObject root, Vector3 offset, float extent )
		{
			var template = new GameObject( root, false, "Held" );
			var body = new GameObject( template, true, "Body" );
			body.LocalPosition = offset;
			// RE meshes face -X. Only turn the visual child, keeping camera space intact.
			body.LocalRotation = Rotation.FromYaw( 180 );
			var visual = template.Components.Create<ReHeldModel>();
			visual.Renderer = body.Components.Create<SkinnedModelRenderer>();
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
			body.Components.Create<ReEntityModel>().ModelPath = animation.body ?? modelPath;
			if ( animation.motion != null )
			{
				var joint = new GameObject( body, true, "Animated joint" );
				joint.Components.Create<ModelRenderer>();
				joint.Components.Create<ReEntityModel>().ModelPath = animation.joint;
				joint.Components.Create<ReJointPlayback>();
			}
			return template;
		}

		protected override object Load()
		{
			if ( prefab != null && !prefab.IsError ) return prefab;
			var mesh = read();
			var size = mesh.Max;
			if ( animation.motion != null )
			{
				try
				{
					if ( !mesh.SelectRigid( animation.motion.Bone, true ) ) animation = default;
				}
				catch ( System.IO.InvalidDataException ) { animation = default; }
			}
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
				item.FlamePath = flamePath;
				item.AcidPath = acidPath;
				item.Configure();
				var offset = HandRig.Offset( modelPath, mesh.Center, Vector3.Forward * (size.x * 0.45f) );
				item.WorldModelPrefab = Template( root, offset, size.x );
			}
			return prefab = builder.Create();
		}

		protected override void Shutdown()
		{
			if ( prefab != null ) PrefabBuilder.Destroy( prefab );
			prefab = null;
		}
	}

	// Resolve through the live piece's URL. No array or sibling object reference
	// has to survive the prefab -> inventory -> camera clone chain.
	public sealed class ReJointPlayback : Component
	{
		static readonly Dictionary<string, ReMotion> clips = new( StringComparer.OrdinalIgnoreCase );
		internal static void Register( string path, ReMotion motion )
		{
			lock ( clips ) clips[path] = motion;
		}

		internal static void Forget( string path )
		{
			lock ( clips ) clips.Remove( path );
		}

		Vector3[] frames;
		float started;
		bool logged;

		protected override void OnStart()
		{
			if ( frames == null ) Begin( true );
		}

		internal void Begin( bool equip )
		{
			string path = GetComponent<ReEntityModel>()?.ModelPath;
			if ( string.IsNullOrEmpty( path ) ) return;
			ReMotion motion;
			lock ( clips ) if ( !clips.TryGetValue( path, out motion ) ) return;
			frames = equip ? motion.Equip : motion.Frames;
			started = Time.Now;
			LocalPosition = Vector3.Zero;
		}

		protected override void OnDisabled()
		{
			frames = null;
			LocalPosition = Vector3.Zero;
		}

		protected override void OnUpdate() => Advance();

		internal void Advance()
		{
			if ( frames == null ) return;
			float elapsed = Time.Now - started;
			LocalPosition = ReMotion.Sample( frames, elapsed );
			if ( !logged && LocalPosition.LengthSquared > 0.0001f )
			{
				logged = true;
				Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE motion applied {frames.Length} frames at {LocalPosition}" );
			}
			if ( elapsed * 60 >= frames.Length - 1 ) frames = null;
		}
	}

	public sealed class ReHeldModel : BaseWeaponModel
	{
		[Property] public bool Close { get; set; }
		[Property] public PointLight Flash { get; set; }
		float flashEnd;
		ReJointPlayback joint;

		internal void Play()
		{
			if ( !joint.IsValid() ) joint = GetComponentInChildren<ReJointPlayback>();
			joint?.Begin( false );
			flashEnd = Time.Now + 0.05f;
			if ( Flash.IsValid() ) Flash.Enabled = true;
		}

		internal void Advance()
		{
			if ( !joint.IsValid() ) joint = GetComponentInChildren<ReJointPlayback>();
			joint?.Advance();
			if ( Flash.IsValid() && Flash.Enabled && Time.Now >= flashEnd ) Flash.Enabled = false;
		}
	}

	public sealed class ReWeapon : BaseCombatWeapon
	{
		bool reported, reportedFlight;
		[Property] public string FlamePath { get; set; }
		[Property] public string AcidPath { get; set; }

		public override bool CanSecondaryAttack() =>
			Profile == (int)WeaponLoader.Style.Cannon && CanPrimaryAttack() && base.CanSecondaryAttack();

		public override void SecondaryAttack()
		{
			if ( Profile != (int)WeaponLoader.Style.Cannon ) return;
			SetNextPrimaryFire( PrimaryDelay );
			Launch( true );
		}

		public override void PrimaryAttack()
		{
			var style = (WeaponLoader.Style)Profile;
			if ( style == WeaponLoader.Style.Cannon || style == WeaponLoader.Style.Flame ||
				style == WeaponLoader.Style.Staple || style == WeaponLoader.Style.Red ||
				style == WeaponLoader.Style.Blue || style == WeaponLoader.Style.Hyper )
				Launch( false );
			else base.PrimaryAttack();
		}

		void Launch( bool acid )
		{
			var style = (WeaponLoader.Style)Profile;
			var ray = AimRay;
			TimeSinceShoot = 0;
			ShootEffects();
			var color = acid ? Color.Green : style switch
			{
				WeaponLoader.Style.Blue => Color.Blue,
				WeaponLoader.Style.Red => Color.Red,
				WeaponLoader.Style.Hyper => Color.Cyan,
				WeaponLoader.Style.Staple => Color.White,
				_ => new Color( 1, 0.35f, 0.05f )
			};
			var orb = Scene.CreateObject( false );
			orb.Name = acid ? "Acid" : style.ToString();
			orb.WorldPosition = ray.Position;
			orb.WorldRotation = Rotation.LookAt( ray.Forward );
			var flight = orb.Components.Create<ReGameProjectile>();
			flight.Weapon = this;
			flight.Source = Attacker;
			flight.Cursor = ray.Position;
			// Keep the visible effect clear of the first-person model while tracing from the camera.
			flight.Offset = orb.WorldRotation * new Vector3( 18, -5, -4 );
			orb.WorldPosition += flight.Offset;
			flight.Direction = ray.Forward;
			flight.Damage = Ballistics.Damage;
			flight.Flame = style == WeaponLoader.Style.Flame;
			flight.Duration = flight.Flame ? 0.34f : 3;
			flight.Report = !reportedFlight;
			reportedFlight = true;
			var light = orb.Components.Create<PointLight>();
			light.LightColor = color * 3;
			light.Radius = style == WeaponLoader.Style.Staple ? 12 : 55;
			string path = style == WeaponLoader.Style.Cannon ? (acid ? AcidPath : FlamePath) : null;
			var renderer = orb.Components.Create<ModelRenderer>();
			if ( path != null ) orb.Components.Create<ReEntityModel>().ModelPath = path;
			else
			{
				renderer.Model = Model.Load( "models/dev/sphere.vmdl" );
				renderer.Tint = color;
				orb.LocalScale = flight.Flame ? new Vector3( 0.38f, 0.09f, 0.09f ) :
					style == WeaponLoader.Style.Staple ? new Vector3( 0.12f, 0.03f, 0.03f ) : Vector3.One * 0.08f;
			}
		}


		[Property] public int Profile { get; set; }

		internal void ResolveHit( SceneTraceResult hit, float damage )
		{
			ShootBullet( hit, damage, 0, AttackDamageTags, true );
			OnShootImpact( new ShotEffect
			{
				Hit = true, HitPosition = hit.EndPosition, HitObject = hit.GameObject,
				Normal = hit.Normal, Surface = hit.Surface
			} );
		}

		internal void Configure()
		{
			var style = (WeaponLoader.Style)Profile;
			bool close = style == WeaponLoader.Style.Close;
			bool burst = style == WeaponLoader.Style.Burst;
			bool rapid = style == WeaponLoader.Style.Rapid;
			HoldBone = "hold_r";
			HoldType = close ? WeaponHolds.Melee : burst ? WeaponHolds.Shotgun :
				rapid ? WeaponHolds.Smg : style == WeaponLoader.Style.Flame || style == WeaponLoader.Style.Cannon ?
				WeaponHolds.Rifle : WeaponHolds.PistolTwoHanded;
			HoldFallback = close ? WeaponHolds.Melee : WeaponHolds.Pistol;
			Handedness = close ? WeaponHandedness.Right : WeaponHandedness.Both;
			UsesAmmo = UsesClips = false;
			bool flame = style == WeaponLoader.Style.Flame;
			PrimaryAutomatic = rapid || flame;
			PrimaryDelay = rapid || flame ? 0.12f : burst ? 0.85f : close ? 0.55f : 0.35f;
			if ( style == WeaponLoader.Style.Cannon ) PrimaryDelay = SecondaryDelay = 1;
			// Sandbox WithAimCone consumes degrees.
			SpreadScale = 1;
			Ballistics = new BallisticConfig
			{
				Pellets = burst ? 6 : 1, Damage = flame ? 4 : style == WeaponLoader.Style.Heavy ? 55 : style == WeaponLoader.Style.Cannon ? 65 : close ? 35 : burst ? 9 : rapid ? 10 : 22,
				Range = close ? 75 : 4096, Radius = close ? 8 : 0,
				SpreadBase = burst ? new Vector2( 10, 8 ) : Vector2.Zero
			};
		}

		protected override void OnRemoved( BaseInventoryComponent inventory )
		{
			RestorePlayer();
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

		PlayerController player;
		bool hideBody, showArms, usePose;

		float equippedAt;
		SkinnedModelRenderer arms;
		Transform rightOffset, leftOffset;
		bool both;

		internal static Vector3 FirstPersonTarget( Vector3 hold )
		{
			// Lift the grip into the lower part of the view and keep the wrists
			// clear of the camera. Never move the eye or change the aim ray.
			return new Vector3( Math.Clamp( hold.x, 15, 21 ),
				Math.Clamp( hold.y, -6, -2 ), Math.Clamp( hold.z, -6, -4 ) );
		}

		protected override void ModifyCamera( CameraComponent camera, ref CameraView view )
		{
			base.ModifyCamera( camera, ref view );
			var owner = Owner;
			if ( IsProxy || !owner.IsValid() || owner.ThirdPerson || camera.RenderExcludeTags.Has( "firstperson" ) )
			{
				RestorePlayer();
				return;
			}

			if ( player != owner || (arms.IsValid() && arms != owner.Renderer) )
			{
				RestorePlayer();
				player = owner;
				equippedAt = Time.Now;
				hideBody = player.HideBodyInFirstPerson;
				showArms = player.ShowArmsInFirstPerson;
				usePose = player.UseFirstPersonAnimation;
			}
			player.HideBodyInFirstPerson = false;
			player.ShowArmsInFirstPerson = true;
			player.UseFirstPersonAnimation = true;
			view.ZNear = Math.Min( view.ZNear, 1f );

			var renderer = player.Renderer;
			if ( !renderer.IsValid() || !renderer.Animation.IsValid || Time.Now - equippedAt < 0.25f ) return;
			if ( !arms.IsValid() )
			{
				if ( !renderer.TryGetBoneTransform( HoldBone, out var hold ) ||
					!renderer.TryGetBoneTransform( "hand_R", out var right ) ) return;
				var grip = view.Transform.ToLocal( hold );
				var shift = FirstPersonTarget( grip.Position ) - grip.Position;
				rightOffset = view.Transform.ToLocal( right );
				rightOffset.Position += shift;
				both = false;
				if ( Handedness == WeaponHandedness.Both && renderer.TryGetBoneTransform( "hand_L", out var left ) )
				{
					both = true;
					leftOffset = view.Transform.ToLocal( left );
					leftOffset.Position += shift;
				}
				arms = renderer;
				Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE player arms {DisplayName} grip={grip.Position} shift={shift}" );
			}

			SetHand( "ik.hand_right", view.Transform.ToWorld( rightOffset ) );
			if ( both ) SetHand( "ik.hand_left", view.Transform.ToWorld( leftOffset ) );
		}

		void SetHand( string key, Transform target )
		{
			var parameters = arms.Animation.Parameters;
			parameters.TrySet( key, arms.WorldTransform.ToLocal( target ) );
			parameters.TrySet( key + ".enabled", true );
		}

		void RestorePlayer()
		{
			if ( arms.IsValid() && arms.Animation.IsValid )
			{
				arms.Animation.Parameters.TrySet( "ik.hand_right.enabled", false );
				if ( both ) arms.Animation.Parameters.TrySet( "ik.hand_left.enabled", false );
			}
			arms = null;
			both = false;
			if ( player.IsValid() )
			{
				player.HideBodyInFirstPerson = hideBody;
				player.ShowArmsInFirstPerson = showArms;
				player.UseFirstPersonAnimation = usePose;
			}
			player = null;
		}

		protected override void OnHolstered()
		{
			RestorePlayer();
			base.OnHolstered();
		}

		protected override void OnDestroy()
		{
			RestorePlayer();
			base.OnDestroy();
		}

		protected override void Think()
		{
			base.Think();
			if ( player.IsValid() && player.ThirdPerson ) RestorePlayer();
			WorldModel?.GetComponent<ReHeldModel>()?.Advance();
		}

		protected override void OnShootEffects( ShotEffect effect )
		{
			base.OnShootEffects( effect );
			if ( effect.NoEvents ) return;
			WorldModel?.GetComponent<ReHeldModel>()?.Play();
			if ( reported ) return;
			reported = true;
			Sandbox.Internal.GlobalSystemNamespace.Log.Info(
				$"RE Engine attack {DisplayName} pellets={Ballistics.Pellets} spread={CurrentSpread} held={WorldModel?.Parent?.Name}" );
		}
	}

	public sealed class ReGameProjectile : Component
	{
		internal ReWeapon Weapon;
		internal GameObject Source;
		internal Vector3 Direction, Cursor, Offset;
		internal float Duration, Damage;
		internal bool Flame, Report;
		float age;

		protected override void OnUpdate()
		{
			if ( Source == null || !Source.IsValid || !Weapon.IsValid() )
			{
				GameObject.Destroy();
				return;
			}
			float step = Math.Min( Duration, Time.Delta );
			Duration -= step;
			age += step;
			var end = Cursor + Direction * ((Flame ? 450 : 650) * step);
			var hit = Scene.Trace.Ray( Cursor, end ).IgnoreGameObjectHierarchy( Source )
				.IgnoreGameObjectHierarchy( Weapon.GameObject ).IgnoreGameObjectHierarchy( GameObject )
				.WithoutTags( "trigger", "playerclip" ).UseHitboxes( true ).Run();
			if ( !hit.Hit && Duration > 0 )
			{
				Cursor = end;
				WorldPosition = end + Offset * Math.Max( 0, 1 - age * 6 );
				if ( Flame ) LocalScale += Vector3.One * (step * 0.45f);
				return;
			}
			if ( Report ) Sandbox.Internal.GlobalSystemNamespace.Log.Info(
				$"RE flight {GameObject.Name} time={age} hit={hit.Hit} target={hit.GameObject?.Name} host={Networking.IsHost}" );
			GameObject.Destroy();
			if ( hit.Hit ) Weapon.ResolveHit( hit, Damage );
		}
	}
}
