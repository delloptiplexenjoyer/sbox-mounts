using System;
using System.IO;
using System.Text;
using REEngine;

static class MaterialChecks
{
	internal static void Run()
	{
		const string file = "Props/textures/sm1310_OfficeChair01A_ALBM.tex";
		var data = new byte[320];
		void Put( int offset, int value ) => BitConverter.GetBytes( value ).CopyTo( data, offset );
		void Text( int offset, string value ) => Encoding.Unicode.GetBytes( value ).CopyTo( data, offset );
		Put( 0, 0x0046444d );
		Put( 4, 0x10001 );
		Put( 16, 128 );
		Put( 36, 1 );
		Put( 64, 96 );
		Put( 96, 152 );
		Put( 112, 192 );
		Text( 128, "Paint" );
		Text( 152, "BaseMetalMap" );
		Text( 192, file );

		var shared = new Materials();
		shared.AddTexture( 0x37b47fe943af127cUL, "small" );
		shared.AddMdf( data );
		var local = new Materials( shared );
		string[] names = { "Paint" };
		if ( local.Match( "paint", names ) != "small" ) throw new InvalidDataException( "Shared color lookup failed" );
		local.AddTexture( 0xaeae018955e8cda1UL, "large" );
		local.AddMdf( data );
		if ( local.Match( "Paint", names ) != "large" ) throw new InvalidDataException( "Streaming map not preferred" );
		Put( 64, int.MaxValue );
		var malformed = new Materials();
		malformed.AddTexture( 0x37b47fe943af127cUL, "wrong" );
		malformed.AddMdf( data );
		malformed.AddMdf( new byte[7] );
		if ( malformed.Match( "Paint", names ) != null ) throw new InvalidDataException( "Invalid slots accepted" );
	}
}
