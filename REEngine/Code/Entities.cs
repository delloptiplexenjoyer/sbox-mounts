using System;
using System.Collections.Generic;
using Sandbox;
using Sandbox.Mounting;

namespace REEngine
{
	// Profiles share the same semantic rules. Never assume that an opaque game-specific
	// object ID means the same thing in two games.
	internal sealed class EntityLoader : ResourceLoader<ReMount>
	{
		enum Kind { Seat, Light, Health }
		static readonly (string Token, string Title, Kind Behavior, int Amount)[] Rules =
		{
			("officechair", "Office Chair", Kind.Seat, 0),
			("wheelchair", "Wheelchair", Kind.Seat, 0),
			("chair", "Chair", Kind.Seat, 0),
			("sofa", "Sofa", Kind.Seat, 0),
			("stool", "Stool", Kind.Seat, 0),
			("flashlight", "Flashlight", Kind.Light, 0),
			("lantern", "Lantern", Kind.Light, 0),
			("lamp", "Lamp", Kind.Light, 0),
			("fluorescentlight", "Fluorescent Light", Kind.Light, 0),
			("ceilinglight", "Ceiling Light", Kind.Light, 0),
			("walllight", "Wall Light", Kind.Light, 0),
			("hanginglight", "Hanging Light", Kind.Light, 0),
			("metallight", "Metal Light", Kind.Light, 0),
			("tunnellight", "Tunnel Light", Kind.Light, 0),
			("shelterlight", "Shelter Light", Kind.Light, 0),
			("herb", "Herb", Kind.Health, 25),
			("firstaid", "First Aid", Kind.Health, 50),
			("medkit", "Medical Kit", Kind.Health, 50),
			("medicine", "Medicine", Kind.Health, 25),
			("foodcan", "Canned Food", Kind.Health, 10),
			("foodbread", "Bread", Kind.Health, 10),
			("foodchips", "Chips", Kind.Health, 10)
		};

		readonly string modelPath, title;
		readonly Func<ReMesh> readMesh;
		readonly Kind kind;
		readonly int amount;
		PrefabFile prefab;

		EntityLoader( string modelPath, string title, Kind kind, int amount, Func<ReMesh> readMesh )
		{
			this.modelPath = modelPath;
			this.readMesh = readMesh;
			this.title = title;
			this.kind = kind;
			this.amount = amount;
			Tags.Add( "item" );
		}

		internal static string Classify( string label )
		{
			string key = label.Replace( "_", "" ).ToLowerInvariant();
			if ( key.Contains( "lightmap" ) || key.Contains( "hook" ) || key.Contains( "memo" ) ||
				key.Contains( "medicinematerial" ) || key.Contains( "broken" ) || key.Contains( "poster" ) ||
				key.Contains( "cabinet" ) || key.Contains( "balance" ) || key.Contains( "lampshade" ) ||
				key.Contains( "leather" ) || key.Contains( "lanternbar" ) || key.Contains( "shadow" ) ) return null;
			foreach ( var rule in Rules )
				if ( key.Contains( rule.Token ) ) return rule.Token;
			return null;
		}

		internal static void Register( MountContext context, IEnumerable<(ulong Hash, string Label, string Path, Func<ReMesh> Read)> models )
		{
			var labels = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
			var counts = new Dictionary<string, int>();
			foreach ( var model in models )
			{
				var token = Classify( model.Label );
				if ( token == null || !labels.Add( model.Label ) ) continue;
				var rule = Array.Find( Rules, r => r.Token == token );
				counts.TryGetValue( token, out int count );
				counts[token] = ++count;
				string title = rule.Title + (count > 1 ? $" {count}" : "");
				// Asset paths must stay stable when another DLC adds a variant.
				string slug = rule.Title.Replace( ' ', '_' ).ToLowerInvariant() + $"_{model.Hash:x16}";
				context.Add( ResourceType.PrefabFile, $"entities/items/{slug}.prefab",
					new EntityLoader( model.Path, title, rule.Behavior, rule.Amount, model.Read ) );
			}
		}

		protected override object Load()
		{
			if ( prefab != null && !prefab.IsError ) return prefab;
			try { return CreatePrefab( readMesh() ); }
			catch ( Exception ex )
			{
				Log.Warning( $"RE Engine prefab {Path} failed for {modelPath}: {ex}" );
				return null;
			}
		}

		PrefabFile CreatePrefab( ReMesh geometry )
		{
			var builder = new PrefabBuilder().WithName( Path ).WithMetadata( "Title", title )
				.WithMetadata( "PreviewModel", modelPath ).WithMetadata( "Group", Host.Title );
			using ( builder.Scope() )
			{
				Game.ActiveScene.Enabled = false;
				var root = new GameObject( true, title );
				root.Components.Create<ModelRenderer>();
				root.Components.Create<ReEntityModel>().ModelPath = modelPath;
				var half = Vector3.Max( geometry.Max, new Vector3( 0.25f ) );
				root.Components.Create<BoxCollider>().Scale = half * 2;
				root.Components.Create<Rigidbody>();
				switch ( kind )
				{
					case Kind.Seat: AddSeat( root, half, geometry.SeatYaw() ); break;
					case Kind.Light: AddLight( root, half ); break;
					case Kind.Health:
						// HealthPickup is provided by Sandbox and may be absent in custom games.
						root.Components.Create<ReHealthUse>().Amount = amount;
						var pickup = Game.TypeLibrary.GetType<Component>( "HealthPickup", true );
						if ( pickup?.GetProperty( "HealthGive" ) != null )
						{
							var component = root.Components.Create( pickup );
							pickup.SetValue( component, "HealthGive", (float)amount );
							if ( pickup.GetProperty( "PickupSound" ) != null )
								pickup.SetValue( component, "PickupSound", ResourceLibrary.Get<SoundEvent>( "sounds/equip_health.sound" ) );
						}
						break;
				}
			}
			return prefab = builder.Create();
		}

		static GameObject Marker( GameObject root, string name, Vector3 position )
		{
			var marker = new GameObject( root, true, name );
			marker.LocalPosition = position;
			return marker;
		}

		static void AddSeat( GameObject root, Vector3 half, float yaw )
		{
			var chair = root.Components.Create<BaseChair>();
			var facing = Rotation.FromYaw( yaw );
			var seat = Vector3.Up * (Math.Min( 18, half.z * 1.6f ) - half.z);
			chair.SeatPosition = Marker( root, "Seat", seat );
			chair.EyePosition = Marker( root, "Eyes", seat + Vector3.Up * 40 );
			chair.SeatPosition.LocalRotation = facing;
			chair.EyePosition.LocalRotation = facing;
			float depth = Math.Abs( yaw ) == 90 ? half.y : half.x;
			float width = Math.Abs( yaw ) == 90 ? half.x : half.y;
			chair.ExitPoints = new[]
			{
				Marker( root, "Front", facing.Forward * (depth + 24) - Vector3.Up * half.z ),
				Marker( root, "Left", facing.Left * (width + 24) - Vector3.Up * half.z ),
				Marker( root, "Right", facing.Right * (width + 24) - Vector3.Up * half.z )
			};
		}

		static void AddLight( GameObject root, Vector3 half )
		{
			var lamp = Marker( root, "Glow", Vector3.Forward * (half.x + 2) );
			var light = lamp.Components.Create<PointLight>();
			light.Radius = 220;
			light.LightColor = new Color( 1, 0.83f, 0.63f );
			light.Intensity = 3;
		}

		protected override void Shutdown()
		{
			if ( prefab != null ) PrefabBuilder.Destroy( prefab );
			prefab = null;
		}
	}
}
