using System;
using System.Collections.Generic;
using System.Text;
using Sandbox;
using Sandbox.Mounting;
using Sandbox.Npcs;
using Sandbox.Npcs.Layers;

namespace REEngine
{
	internal sealed class CreatureLoader : ResourceLoader<ReMount>
	{
		readonly string modelPath, title;
		readonly Func<ReMesh> read;
		PrefabFile prefab;

		CreatureLoader( string path, string title, Func<ReMesh> read )
		{
			modelPath = path;
			this.title = title;
			this.read = read;
			Tags.Add( "npc" );
		}

		internal static bool Candidate( string name )
		{
			if ( name == null || name.Length < 6 || name.Length > 9 ||
				!name.StartsWith( "em", StringComparison.OrdinalIgnoreCase ) ) return false;
			for ( int i = 2; i < name.Length; ++i )
				if ( name[i] < '0' || name[i] > '9' ) return false;
			return true;
		}

		// Require evidence of a complete creature. Most em files are partial models,
		// clothing, accessories, effects or facial rigs.
		internal static string Classify( byte[] data )
		{
			if ( data == null || data.Length < 192 ) return null;
			long table = BitConverter.ToInt64( data, 120 );
			int count = BitConverter.ToUInt16( data, 18 );
			if ( count < 3 || count > 2048 || table < 128 || table > data.Length - count * 8 ) return null;
			var nodes = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			bool wings = false;
			for ( int i = 0; i < count; i++ )
			{
				long start = BitConverter.ToInt64( data, (int)table + i * 8 );
				if ( start < 128 || start >= data.Length ) return null;
				int end = Array.IndexOf( data, (byte)0, (int)start, Math.Min( 256, data.Length - (int)start ) );
				if ( end < 0 ) return null;
				string node = Encoding.UTF8.GetString( data, (int)start, end - (int)start );
				nodes.Add( node );
				if ( i < data[129] && node.Contains( "_wing", StringComparison.OrdinalIgnoreCase ) ) wings = true;
			}
			if ( !nodes.Contains( "root" ) ) return null;
			if ( wings ) return "Winged Insect";
			if ( nodes.Contains( "leg_00" ) && nodes.Contains( "spine_00" ) ) return "Centipede";
			if ( nodes.Contains( "Leg_A_01" ) && nodes.Contains( "Leg_B_01" ) ) return "Crawler";
			if ( nodes.Contains( "Lleg_000" ) && nodes.Contains( "Head" ) ) return "Insect";
			if ( nodes.Contains( "Hip" ) && nodes.Contains( "Head_02" ) && nodes.Contains( "Neck" ) &&
				nodes.Contains( "L_Foot" ) && nodes.Contains( "R_Foot" ) )
			{
				float height = BitConverter.ToSingle( data, 172 ) - BitConverter.ToSingle( data, 156 );
				return height < 0.75f ? "Crawler" : height > 2.5f ? "Brute" : "Stalker";
			}
			return null;
		}

		internal static void Register( MountContext context, string name, ulong hash, string path,
			Func<ReMesh> read, Func<byte[]> directory )
		{
			if ( !Candidate( name ) ) return;
			string category = Classify( directory() );
			if ( category == null ) return;
			string slug = category.Replace( ' ', '_' ).ToLowerInvariant();
			context.Add( ResourceType.PrefabFile, $"entities/npcs/{slug}_{name.ToLowerInvariant()}_{hash:x16}.prefab",
				new CreatureLoader( path, $"{category} {name.Substring( 2 )}", read ) );
		}

		protected override object Load()
		{
			if ( prefab != null && !prefab.IsError ) return prefab;
			var mesh = read();
			float height = Math.Clamp( mesh.Max.z * 2, 8, 140 );
			float radius = Math.Clamp( Math.Min( mesh.Max.x, mesh.Max.y ), 3, Math.Min( height * 0.45f, 22 ) );
			var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
				.WithMetadata( "PreviewModel", modelPath ).WithMetadata( "Group", Host.Title );
			using ( builder.Scope() )
			{
				Game.ActiveScene.Enabled = false;
				var root = new GameObject( true, title );
				root.Tags.Add( "npc" );
				var body = new GameObject( root, true, "Body" );
				body.LocalPosition = Vector3.Up * mesh.Max.z;
				body.LocalRotation = Rotation.FromYaw( 180 );
				var renderer = body.Components.Create<SkinnedModelRenderer>();
				body.Components.Create<ReEntityModel>().ModelPath = modelPath;
				var collider = root.Components.Create<CapsuleCollider>();
				collider.Start = Vector3.Up * radius;
				collider.End = Vector3.Up * (height - radius);
				collider.Radius = radius;
				var physics = root.Components.Create<Rigidbody>();
				physics.Locking = new PhysicsLock { Pitch = true, Roll = true };
				var agent = root.Components.Create<NavMeshAgent>();
				agent.Radius = radius;
				agent.Height = height;
				var npc = root.Components.Create<ReCreature>();
				npc.Renderer = renderer;
				npc.DisplayName = title;
				npc.Faction = Factions.Monster;
				npc.EyeHeight = height * 0.8f;
				npc.MaxHealth = npc.Health = Math.Clamp( height * 1.5f, 15, 200 );
				npc.Reach = radius + 32;
				var movement = root.Components.Create<NavigationLayer>();
				movement.MovementMode = NavigationLayer.MovementModes.Kinematic;
				movement.WalkSpeed = 60;
				movement.RunSpeed = 125;
				movement.RunDistance = 140;
			}
			return prefab = builder.Create();
		}

		protected override void Shutdown()
		{
			if ( prefab != null ) PrefabBuilder.Destroy( prefab );
			prefab = null;
		}
	}

	public sealed class ReCreature : BaseNpc
	{
		[Property] public float Reach { get; set; } = 48;
		TimeUntil scan, attack, wander;
		Vector3 home;
		bool chasing;

		protected override void OnStart()
		{
			base.OnStart();
			home = WorldPosition;
		}

		protected override void Think()
		{
			if ( !Networking.IsHost || !scan || Movement == null ) return;
			scan = 0.25f;
			PlayerController target = null;
			float nearest = 700;
			foreach ( var player in Scene.GetAllComponents<PlayerController>() )
			{
				if ( !player.Enabled || !IsLiveTarget( player.GameObject ) ) continue;
				float distance = (player.WorldPosition - WorldPosition).Length;
				if ( distance >= nearest ) continue;
				var trace = Scene.Trace.Ray( EyePosition, player.WorldPosition + Vector3.Up * 30 )
					.IgnoreGameObjectHierarchy( GameObject ).IgnoreGameObjectHierarchy( player.GameObject ).Run();
				if ( trace.Hit ) continue;
				nearest = distance;
				target = player;
			}
			if ( target == null )
			{
				if ( chasing || wander )
				{
					wander = 4;
					Movement.MoveTo( home + Rotation.FromYaw( Random.Shared.Next( 360 ) ).Forward * 150, 12 );
				}
				chasing = false;
				return;
			}

			chasing = true;
			if ( nearest > Reach )
			{
				Movement.MoveTo( target.WorldPosition, Reach * 0.65f, null, target.GameObject );
				return;
			}
			Movement.Stop();
			if ( !attack ) return;
			attack = 1.2f;
			var victim = target.GameObject.GetComponent<IDamageable>();
			victim?.OnDamage( new DamageInfo( MaxHealth < 50 ? 4 : 10, GameObject, null ) { Position = target.WorldPosition } );
		}

		protected override GameObject CreateRagdoll() => null;
	}
}
