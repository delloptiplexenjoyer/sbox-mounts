namespace REEngine
{
	public sealed class RE7Mount : ReMount
	{
		public override string Ident => "re7";
		public override string Title => "Resident Evil 7 biohazard";
		internal override string HandProfile( string name ) => name?.ToLowerInvariant() switch
		{
			"wp1010_handgun" or "wp1210_handgun" or "wp1240_miahandgun" => "Handgun",
			"wp1340_chrishandgun" => "Handgun_Albert",
			"wp1140_magnum" => "Magnum",
			"wp1030_shotgun" => "ShotGun",
			"wp1230_pumpshotgun" or "wp1330_chrisshotgun" => "ShotGunP",
			"wp1160_machinegun" => "MachineGun",
			"wp1110_portablecannon" => "Cannon",
			"wp1000_gasburner" => "Burner",
			"wp1380_hyperblaster" => "HyperBlaster",
			"wp1381_blueblaster" => "BlueBlaster",
			"wp1382_redblaster" => "RedBlaster",
			_ => null
		};

		public override long? SteamAppId => 418370;
	}
}
