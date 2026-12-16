using System;
using System.IO;
using System.Text;
using REEngine;

static class EntityChecks
{
	internal static void Run()
	{
		foreach ( string magic in new[] { "SCN", "PFB" } )
		{
			var data = new byte[192];
			Encoding.ASCII.GetBytes( magic ).CopyTo( data, 0 );
			data[8] = 1;
			data[32] = 64;
			data[64] = 72;
			Encoding.Unicode.GetBytes( "Props/sm1800_Herb00A/sm1800_Herb00A.mesh" ).CopyTo( data, 72 );
			const ulong key = 0xcac5359278453e85;
			var names = new EntityNames();
			names.Read( data );
			if ( EntityLoader.Classify( names.Find( key, "shmat_1" ) ) != "herb" )
				throw new InvalidDataException( "Missing entity reference" );
			names = new EntityNames();
			data[64] = 255;
			names.Read( data );
			data[32] = 255;
			names.Read( data );
			if ( names.Find( key, null ) != null ) throw new InvalidDataException( "Invalid resource pointer accepted" );
		}

		var scene = new byte[192];
		Encoding.ASCII.GetBytes( "SCN" ).CopyTo( scene, 0 );
		scene[8] = 1;
		scene[32] = 64;
		scene[64] = 72;
		Encoding.Unicode.GetBytes( "Environment/mesh/Chapter1/c01_Kitchen01.mesh" ).CopyTo( scene, 72 );
		var rooms = new EntityNames();
		rooms.Read( scene );
		if ( !rooms.Environments.TryGetValue( 0x7761b3b71ad88483, out var kitchen ) || kitchen != "c01_Kitchen01" )
			throw new InvalidDataException( "Missing kitchen scene reference" );
		var game = new RE7Mount();
		if ( game.MapSection( kitchen.ToLowerInvariant() ) != "guest_house" ||
			game.MapSection( "c01_b1a" ) != "guest_house_basement" ||
			game.MapSection( "c04_shipb2corridor04past" ) != null ||
			game.MapSection( "c03_gh1flowerroom01" ) != "greenhouse" ||
			game.MapSection( "c03_ghinsidelow01" ) != null )
			throw new InvalidDataException( "Map section classification" );
		var min = new Vector3( -25, -20, -30 );
		var max = new Vector3( 15, 40, 20 );
		var origin = ReMount.MapOrigin( min, max, -4 );
		if ( origin != new Vector3( -5, 10, -26 ) || (min - origin).z + 4 != 0 )
			throw new InvalidDataException( "Map placement" );

		if ( EntityLoader.Classify( "Leather_Backsheet" ) != null ||
			EntityLoader.Classify( "MedicineCabinet" ) != null ||
			EntityLoader.Classify( "Office_Chair" ) != "officechair" ||
			EntityLoader.Classify( "TableLamp01" ) != "lamp" )
			throw new InvalidDataException( "Unexpected entity classification" );
	}
}
