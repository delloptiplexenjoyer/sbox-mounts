using System;
using System.IO;
using System.Text;
using REEngine;

static class CreatureChecks
{
	internal static void Run()
	{
		if ( !CreatureLoader.Candidate( "EM1234" ) || CreatureLoader.Candidate( "em1234_L_Arm" ) ||
			CreatureLoader.Candidate( "sm1234" ) ) throw new InvalidDataException( "Wrong NPC candidate" );

		var data = new byte[384];
		string[] bones = { "root", "Hip", "Head_02", "Neck", "L_Foot", "R_Foot" };
		data[18] = (byte)bones.Length;
		data[120] = 192;
		BitConverter.GetBytes( 1.8f ).CopyTo( data, 172 );
		for ( int i = 0; i < bones.Length; i++ )
		{
			int start = 256 + 16 * i;
			BitConverter.GetBytes( start ).CopyTo( data, 192 + 8 * i );
			Encoding.ASCII.GetBytes( bones[i] ).CopyTo( data, start );
		}
		if ( CreatureLoader.Classify( data ) != "Stalker" ) throw new InvalidDataException( "Complete rig rejected" );
		data[18]--;
		if ( CreatureLoader.Classify( data ) != null ) throw new InvalidDataException( "Partial rig accepted" );
		data[18]++;
		data[193] = 255;
		if ( CreatureLoader.Classify( data ) != null || CreatureLoader.Classify( new byte[12] ) != null )
			throw new InvalidDataException( "Invalid NPC table accepted" );
	}
}
