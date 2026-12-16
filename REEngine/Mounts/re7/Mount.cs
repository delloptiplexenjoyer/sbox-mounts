namespace REEngine
{
	public sealed class RE7Mount : ReMount
	{
		public override string Ident => "re7";
		public override string Title => "Resident Evil 7 biohazard";
		// These environment meshes already share chapter coordinates. Keep
		// alternate timelines, distant proxies and scripted sets out of the layout.
		internal override string MapSection( string name )
		{
			if ( name.Contains( "past" ) || name.Contains( "low01" ) || name.Contains( "fakeset" ) ||
				name.EndsWith( "fb" ) || name.Contains( "shadow" ) ) return null;
			if ( name.StartsWith( "c01_outside" ) ) return "guest_house_exterior";
			if ( name.StartsWith( "c01_b1" ) ) return "guest_house_basement";
			if ( name.StartsWith( "c01_" ) ) return "guest_house";
			if ( name.StartsWith( "c03_mainhousoutside" ) ) return "main_house_exterior";
			if ( name.StartsWith( "c03_mainhouse" ) ) return "main_house";
			if ( name.StartsWith( "c03_rightareab1" ) ) return "processing_area";
			if ( name.StartsWith( "c03_rightarea" ) ) return "main_house_east";
			if ( name.StartsWith( "c03_oldhouse" ) ) return "old_house";
			if ( name.StartsWith( "c03_gh" ) ) return "greenhouse";
			if ( name.StartsWith( "c03_trailerhouse" ) ) return "trailer";
			if ( name.StartsWith( "c03_cow" ) ) return "barn";
			if ( name.StartsWith( "c03_boat" ) ) return "boat_house";
			if ( name.StartsWith( "c03_leftarea" ) ) return "testing_area";
			if ( name.StartsWith( "c03_garden" ) ) return "yard";
			if ( name.StartsWith( "c04_ship" ) ) return "wrecked_ship";
			if ( name.StartsWith( "c04_cave" ) ) return "mines";
			if ( name.StartsWith( "c04_swamp" ) || name.StartsWith( "c04_cottage" ) ) return "swamp";
			if ( name.StartsWith( "c04_tanker" ) ) return "tanker";
			return null;
		}

		// Chapter coordinates in Sandbox units. Each point is five units above
		// a sampled floor with standing clearance in the RE7 RT environment.
		internal override (string Room, Vector3 Position)? MapStart( string section ) => section switch
		{
			"barn" => ("c03_CowRoom05", new Vector3( -415.64f, -2233.25f, 70.75f )),
			"boat_house" => ("c03_Boat1FBridge01", new Vector3( -2864.57f, -930.07f, 38.46f )),
			"greenhouse" => ("c03_GH1FHallway01", new Vector3( -3106.34f, -1230.97f, -111.14f )),
			"guest_house" => ("c01_Living01", new Vector3( -236.22f, -367.45f, 3.03f )),
			"guest_house_basement" => ("c01_B1f", new Vector3( -456.69f, -472.44f, -261.45f )),
			"guest_house_exterior" => ("c01_Outside01", new Vector3( 1548.14f, -1165.41f, 80.72f )),
			"main_house" => ("c03_MainHouse1FLiving", new Vector3( -42.02f, -459.86f, 5.00f )),
			"main_house_east" => ("c03_RightArea1FOffice", new Vector3( 4.33f, 525.40f, 5.04f )),
			"main_house_exterior" => ("c03_MainHousOutside", new Vector3( -1235.44f, -1382.56f, 295.42f )),
			"mines" => ("c04_CaveMine", new Vector3( 4235.95f, 2427.72f, -29.84f )),
			"old_house" => ("c03_OldHouse1FRoom02", new Vector3( -3244.52f, 1092.02f, -111.20f )),
			"processing_area" => ("c03_RightAreaB1FMorgue", new Vector3( -574.29f, 1089.28f, -201.69f )),
			"swamp" => ("c04_CottageSwamp01", new Vector3( 2248.14f, -1723.39f, -50.64f )),
			"tanker" => ("c04_TankerBack", new Vector3( -1432.20f, -3217.36f, 650.59f )),
			"testing_area" => ("c03_LeftArea1FTraproom", new Vector3( -1010.40f, -2327.28f, -17.88f )),
			"trailer" => ("c03_TrailerHouse", new Vector3( 75.08f, 28.32f, 30.93f )),
			"wrecked_ship" => ("c04_Ship1FCabinB", new Vector3( -1304.48f, -2378.63f, 847.52f )),
			"yard" => ("c03_GardenArea1", new Vector3( -7291.37f, -3172.18f, -155.06f )),
			_ => null
		};

		// Estimated from the posed hand meshes and the original, uncentered model
		// geometry. Values are in first-person view coordinates relative to R_Wep.
		internal override (string Clip, Vector3 Pivot)? HandProfile( string name ) => name?.ToLowerInvariant() switch
		{
			"wp1010_handgun" => ("Handgun", new Vector3( 6, 0, 1.7f )),
			"wp1210_handgun" => ("Handgun", new Vector3( 5.6f, 0.2f, 1.7f )),
			"wp1240_miahandgun" => ("Handgun", new Vector3( 5.7f, 0.1f, 1.6f )),
			"wp1340_chrishandgun" => ("Handgun_Albert", new Vector3( 6.4f, 0.2f, 1.5f )),
			"wp1140_magnum" => ("Magnum", new Vector3( 6.7f, 0.3f, 1.8f )),
			"wp1030_shotgun" => ("ShotGun", new Vector3( 7.6f, 1.2f, 0.5f )),
			"wp1230_pumpshotgun" => ("ShotGunP", new Vector3( 10.1f, 1.1f, 0.6f )),
			"wp1330_chrisshotgun" => ("ShotgunA", new Vector3( 8.2f, 0.4f, -1.4f )),
			"wp1160_machinegun" => ("MachineGun", new Vector3( 9.6f, 0.3f, -0.6f )),
			"wp1110_portablecannon" => ("Cannon", new Vector3( 11.7f, 1, 2.7f )),
			"wp1000_gasburner" => ("Burner", new Vector3( 13.8f, 0.9f, 0.1f )),
			"wp1380_hyperblaster" => ("HyperBlaster", new Vector3( 6, 0, 1.7f )),
			"wp1381_blueblaster" => ("BlueBlaster", new Vector3( 6, 0, 1.7f )),
			"wp1382_redblaster" => ("RedBlaster", new Vector3( 6, 0, 1.7f )),
			_ => null
		};

		public override long? SteamAppId => 418370;
	}
}
