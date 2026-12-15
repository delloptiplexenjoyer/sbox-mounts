namespace REEngine
{
	public sealed class RE7Mount : ReMount
	{
		public override string Ident => "re7";
		public override string Title => "Resident Evil 7 biohazard";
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

		// Model-space correction for the supporting palm, carried by the animated grip.
		internal override Vector3 SupportOffset( string name ) => name?.ToLowerInvariant() switch
		{
			"wp1330_chrisshotgun" => new Vector3( -0.9f, -1, -1.9f ),
			"wp1160_machinegun" => new Vector3( 0.5f, 0.4f, -0.7f ),
			_ => Vector3.Zero
		};

		public override long? SteamAppId => 418370;
	}
}
