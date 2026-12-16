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

		GameObject Template( GameObject root, Vector3 offset, float extent, bool firstPerson )
		{
			var template = new GameObject( root, false, firstPerson ? "View" : "Held" );
			var body = new GameObject( template, true, "Body" );
			body.LocalPosition = offset;
			// RE meshes face -X. Only turn the visual child, keeping camera space intact.
			body.LocalRotation = Rotation.FromYaw( 180 );
			var visual = template.Components.Create<ReHeldModel>();
			visual.Renderer = body.Components.Create<SkinnedModelRenderer>();
			if ( firstPerson )
			{
				visual.PosePrefab = ReHeldModel.PoseFor( style );
				visual.Fallback = new Vector3( 13 + extent, -5, -5 );
			}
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
				item.WorldModelPrefab = Template( root, offset, size.x, false );
				item.ViewModelPrefab = Template( root, offset, size.x, true );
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
		[Property] public string PosePrefab { get; set; }
		[Property] public Vector3 Fallback { get; set; }

		internal static string PoseFor( WeaponLoader.Style style )
		{
			string name = style switch
			{
				WeaponLoader.Style.Close => "crowbar",
				WeaponLoader.Style.Burst => "shotgun",
				WeaponLoader.Style.Rapid => "mp5",
				WeaponLoader.Style.Flame or WeaponLoader.Style.Cannon => "m4a1",
				_ => "colt1911"
			};
			return $"weapons/{name}/{name}_vm.prefab";
		}

		protected override void OnStart()
		{
			base.OnStart();
			if ( string.IsNullOrEmpty( PosePrefab ) ) return;
			var visible = Renderer;
			var body = visible.GameObject;
			var effectOffset = MuzzleGameObject.LocalPosition;
			var offset = body.LocalPosition;
			body.LocalPosition = Fallback;
			MuzzleGameObject.LocalPosition += Fallback - offset;
			GameObject driver = null;
			try
			{
				// Read only the installed graph and rig. Never clone the source prefab's
				// events, effects or visible geometry into the player's camera.
				var prefab = GameObject.GetPrefab( PosePrefab );
				var source = prefab?.GetComponent<BaseWeaponModel>( true )?.Renderer;
				var hands = Model.Load( "weapons/shared/first_person/v_first_person_arms_human.vmdl" );
				if ( !source.IsValid() || source.Model == null || source.Model.IsError ||
					source.Animation.Graph == null || hands == null || hands.IsError )
					throw new InvalidOperationException( "Missing Sandbox view rig" );

				driver = new GameObject( GameObject, true, "First person pose" );
				var skeleton = driver.Components.Create<SkinnedModelRenderer>();
				skeleton.RenderOptions.Game = false;
				skeleton.RenderType = ModelRenderer.ShadowRenderType.Off;
				skeleton.Model = source.Model;
				skeleton.Animation.Graph = source.Animation.Graph;
				skeleton.UseAnimGraph = true;
				skeleton.CreateBoneObjects = true;
				var arms = new GameObject( driver, true, "Sandbox arms" ).Components.Create<SkinnedModelRenderer>();
				arms.RenderType = ModelRenderer.ShadowRenderType.Off;
				arms.Model = hands;
				arms.BoneMergeTarget = skeleton;
				arms.CreateBoneObjects = true;
				viewBody = body;
				viewArms = arms;
				palmOffset = offset;
				tipOffset = effectOffset;
				Renderer = skeleton;
				Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE first person rig ready {PosePrefab}" );
			}
			catch ( Exception ex )
			{
				viewBody = null;
				Renderer = visible;
				body.SetParent( GameObject, false );
				body.LocalPosition = Fallback;
				MuzzleGameObject.SetParent( GameObject, false );
				MuzzleGameObject.LocalPosition = effectOffset + Fallback - offset;
				if ( driver != null ) driver.Destroy();
				Sandbox.Internal.GlobalSystemNamespace.Log.Warning( $"RE first person fallback {PosePrefab} {ex.Message}" );
			}
		}

		GameObject viewBody;
		SkinnedModelRenderer viewArms;
		Vector3 palmOffset, tipOffset;

		// Convert the neutral view pose to wrist space once. Parenting then
		// carries both the model and effect through the full animation.
		internal static Transform BindToHand( Transform wrist, Vector3 position, Rotation facing ) =>
			wrist.ToLocal( new Transform( position, facing ) );

		internal static Vector3 ViewPosition( Transform root, Transform anchor, Vector3 offset ) =>
			root.ToLocal( anchor ).Position + offset;

		// Match the three landmarks used by HandRig.Register on the source clip.
		// Sample a complete set from one renderer to avoid mixing animation frames.
		static bool TryPalm( SkinnedModelRenderer rig, out Transform anchor )
		{
			anchor = default;
			if ( !rig.TryGetBoneTransform( "finger_middle_0_R", out var middle ) ||
				!rig.TryGetBoneTransform( "finger_thumb_1_R", out var thumb ) ||
				!rig.TryGetBoneTransform( "finger_middle_1_R", out var curled ) ) return false;

			var span = (middle.Position - curled.Position).Length;
			if ( !(span > 0.01f && span < 10f && (thumb.Position - middle.Position).Length < 12f) )
				return false;
			anchor = new Transform( HandRig.Palm( middle.Position, thumb.Position, curled.Position ), Rotation.Identity );
			return true;
		}

		// Keep pitch and yaw from the animation, but keep the top of the
		// held visual upright in view space even when the wrist twists.
		internal static Rotation Upright( Rotation motion ) =>
			Rotation.LookAt( motion.Forward, Vector3.Up );

		GameObject gripPivot;
		Rotation neutralWrist;
		bool bound, warned;
		float? readyAt;

		protected override void OnUpdate()
		{
			base.OnUpdate();
			AlignView();
		}

		internal void AlignView()
		{
			if ( bound )
			{
				if ( !gripPivot.IsValid() ) return;
				var current = GameObject.WorldTransform.ToLocal( gripPivot.Parent.WorldTransform ).Rotation;
				gripPivot.LocalRotation = current.Inverse * Upright( current * neutralWrist.Inverse );
				return;
			}
			if ( !viewBody.IsValid() || !Renderer.IsValid() || !viewArms.IsValid() ) return;
			readyAt ??= Time.Now + 0.45f;
			var root = GameObject.WorldTransform;
			var wrist = Renderer.GetBoneObject( "hand_R" ) ?? viewArms.GetBoneObject( "hand_R" ) ?? Renderer.GetBoneObject( "hold_R" );
			string source;
			if ( TryPalm( Renderer, out var anchor ) ) source = "driver palm";
			else if ( TryPalm( viewArms, out anchor ) ) source = "arms palm";
			else if ( Renderer.TryGetBoneTransform( "hold_R", out anchor ) ) source = "hold_R";
			else if ( wrist.IsValid() ) { anchor = wrist.WorldTransform; source = wrist.Name; }
			else { WarnGrip( "missing wrist and palm" ); return; }

			var palm = ViewPosition( root, anchor, Vector3.Zero );
			if ( !(palm.Length > 0.01f && palm.Length < 100f) ) { WarnGrip( $"invalid palm {palm}" ); return; }
			viewBody.LocalPosition = palm + palmOffset;
			MuzzleGameObject.LocalPosition = palm + tipOffset;
			if ( Time.Now < readyAt.Value ) return;
			if ( !wrist.IsValid() ) { WarnGrip( "tracking palm without wrist object" ); return; }
			var local = root.ToLocal( wrist.WorldTransform );
			if ( !((local.Position - palm).Length < 12f) ) { WarnGrip( $"wrist {local.Position} palm {palm}" ); return; }

			neutralWrist = local.Rotation;
			gripPivot = new GameObject( wrist, true, "View palm" );
			gripPivot.LocalTransform = BindToHand( local, palm, Rotation.Identity );
			viewBody.SetParent( gripPivot, false );
			viewBody.LocalPosition = palmOffset;
			MuzzleGameObject.SetParent( gripPivot, false );
			MuzzleGameObject.LocalPosition = tipOffset;
			bound = true;
			Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE first person grip {PosePrefab} bound to {wrist.Name} via {source} offset={palmOffset}" );
		}

		void WarnGrip( string reason )
		{
			if ( warned || Time.Now < readyAt.Value ) return;
			warned = true;
			Sandbox.Internal.GlobalSystemNamespace.Log.Warning( $"RE first person grip {PosePrefab} {reason}" );
		}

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

		protected override void PlaceViewModel( CameraComponent camera, in CameraView view )
		{
			base.PlaceViewModel( camera, in view );
			ViewModel?.GetComponent<ReHeldModel>()?.AlignView();
		}

		protected override void Think()
		{
			base.Think();
			ViewModel?.GetComponent<ReHeldModel>()?.Advance();
			WorldModel?.GetComponent<ReHeldModel>()?.Advance();
		}

		protected override void OnShootEffects( ShotEffect effect )
		{
			base.OnShootEffects( effect );
			if ( effect.NoEvents ) return;
			ViewModel?.GetComponent<ReHeldModel>()?.Play();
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
