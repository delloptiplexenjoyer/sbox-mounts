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
