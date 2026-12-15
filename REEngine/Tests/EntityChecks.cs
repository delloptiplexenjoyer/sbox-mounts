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

		if ( EntityLoader.Classify( "Leather_Backsheet" ) != null ||
			EntityLoader.Classify( "MedicineCabinet" ) != null ||
			EntityLoader.Classify( "Office_Chair" ) != "officechair" ||
			EntityLoader.Classify( "TableLamp01" ) != "lamp" )
			throw new InvalidDataException( "Unexpected entity classification" );
	}
}
