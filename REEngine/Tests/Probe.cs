using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using REEngine;

class Probe
{
	static void Check( bool ok )
	{
		if ( !ok ) throw new InvalidDataException( "Reader assertion failed" );
	}

	static void Fixture( bool compress )
	{
		byte[] data = new byte[72];
		using var raw = new MemoryStream( data );
		using var tex = new BinaryWriter( raw );
		tex.Write( 0x00584554 );
		tex.Write( 35 );
		tex.Write( 0x00040004 );
		tex.Write( 0x10010001 );
		tex.Write( 98 );
		raw.Position = 40;
		tex.Write( 56L );
		tex.Write( 16 );
		tex.Write( 16 );
		data[71] = 123;
		using var payload = new MemoryStream();
		if ( compress )
		{
			using var deflate = new DeflateStream( payload, CompressionMode.Compress, true );
			deflate.Write( data );
		}
		else payload.Write( data );

		using var pak = new MemoryStream();
		using var writer = new BinaryWriter( pak );
		writer.Write( 0x414b504b );
		writer.Write( 4 );
		writer.Write( 1 );
		writer.Write( 0 );
		writer.Write( 123L );
		writer.Write( 64L );
		writer.Write( payload.Length );
		writer.Write( 72L );
		writer.Write( compress ? 1025L : 1024L );
		writer.Write( 0L );
		writer.Write( payload.ToArray() );
		pak.Position = 0;
		var entry = PakEntry.Index( "fixture", pak ).Single();
		var t = Tex.Parse( entry.Read( pak, 56 ), entry.Length );
		Check( t != null && t.Size == 16 && t.Offset == 56 );
		Check( entry.Read( pak, 72 ).SequenceEqual( data ) );
		Check( Tex.Parse( data, 71 ) == null && Tex.Parse( new byte[7], 7 ) == null );
		data[40] = 0;
		Check( Tex.Parse( data, 72 ) == null );
		pak.SetLength( pak.Length - 1 );
		pak.Position = 0;
		Check( PakEntry.Index( "fixture", pak ).Count == 0 );
		pak.SetLength( 18 );
		pak.Position = 0;
		Check( PakEntry.Index( "fixture", pak ).Count == 0 );
	}

	static void MotionFixture()
	{
		var data = new byte[768];
		void Put( int at, int value ) => BitConverter.GetBytes( value ).CopyTo( data, at );
		void Name( int at, string value ) => System.Text.Encoding.Unicode.GetBytes( value ).CopyTo( data, at );
		Put( 0, 524 ); Put( 4, 0x74736c6d ); Put( 16, 80 ); Put( 32, 52 );
		Put( 48, 1 ); Name( 52, "wp9999" ); Put( 80, 96 );
		Put( 96, 492 ); Put( 100, 0x20746f6d ); Put( 112, 256 ); Put( 120, 128 );
		Put( 184, 192 ); Put( 208, 0x10002 ); Put( 216, 60 );
		Put( 224, 0x10001 ); Put( 232, 144 ); Put( 240, 0x2000f2 );
		Put( 244, 2 ); Put( 248, 480 ); Put( 252, 496 );
		Name( 288, "wp9999_Shoot" ); Put( 352, 272 ); Put( 448, 448 );
		Name( 544, "_01" ); data[577] = 2; Put( 612, BitConverter.SingleToInt32Bits( 0.1f ) );
		var clip = ReMotion.Read( data, out var id );
		Check( id == "wp9999" && clip?.Bone == "_01" && clip.Frames.Length == 3 );
		Check( Math.Abs( clip.Frames[1].x + 1.968504f ) < 0.001f );
		Check( ReMotion.Sample( clip.Frames, 0 ) == Vector3.Zero );
		Check( Math.Abs( ReMotion.Sample( clip.Frames, 0.5f / 60 ).x + 0.984252f ) < 0.001f );
		Check( ReMotion.Sample( clip.Frames, 2f / 60 ) == Vector3.Zero );
		Check( ReMotion.Sample( clip.Frames, 3 ) == Vector3.Zero );
		Check( ReMotion.Sample( null, 0 ) == Vector3.Zero );
		for ( int i = 0; i < 616; i++ ) Check( ReMotion.Read( data.Take( i ).ToArray(), out _ ) == null );
		Put( 252, int.MaxValue );
		Check( ReMotion.Read( data, out _ ) == null );
	}

	static void Main( string[] args )
	{
		MotionFixture();
		HandChecks.Run();
		Check( WeaponLoader.Classify( "wp1110_PortableCannon" ) == WeaponLoader.Style.Cannon );
		Check( WeaponLoader.Classify( "wp1000_GasBurner" ) == WeaponLoader.Style.Flame );
		Check( WeaponLoader.Classify( "wp1111_FlameBullet" ) == WeaponLoader.Style.None );
		Check( WeaponLoader.Classify( "wp1381_BlueBlaster" ) == WeaponLoader.Style.Blue );
		MeshChecks.Run();
		MaterialChecks.Run();
		EntityChecks.Run();
		CreatureChecks.Run();
		Check( WeaponLoader.Classify( "wp0020_Knife" ) == WeaponLoader.Style.Close );
		Check( WeaponLoader.Classify( "WP999999_HANDGUN" ) == WeaponLoader.Style.Standard );
		Check( WeaponLoader.Classify( "wp1160_machinegun" ) == WeaponLoader.Style.Rapid );
		Check( WeaponLoader.Classify( "wp1230_PumpShotgun" ) == WeaponLoader.Style.Burst );
		foreach ( var name in new[] { null, "wp1000", "wp1234_BrokenHandgun", "wp1011_HandgunBullet", "wp9999_Knife_mat", "wp/123_Knife", "wp1250_Candle" } )
			Check( WeaponLoader.Classify( name ) == WeaponLoader.Style.None );
		Fixture( false );
		Fixture( true );
		Console.WriteLine( "Fixtures passed" );
		foreach ( var path in args )
		{
			using var file = File.OpenRead( path );
			var entries = PakEntry.Index( path, file );
			int count = 0, models = 0;
			long bytes = 0;
			foreach ( var entry in entries )
			{
				var header = entry.Read( file, 56 );
				if ( ReMesh.Supported( header, entry.Length ) )
				{
					var mesh = new ReMesh( entry.Read( file, (int)entry.Length ) );
					Check( mesh.Indices.All( i => i >= 0 && i < mesh.Vertices.Count ) );
					models++;
					continue;
				}
				var tex = Tex.Parse( header, entry.Length );
				if ( tex == null ) continue;
				if ( count == 0 ) Console.WriteLine( $"First: {entry.Hash:x16} {tex.Width}x{tex.Height} {(int)tex.Format}" );
				Check( entry.Read( file, tex.Offset + tex.Size ) != null );
				count++;
				bytes += tex.Size;
			}
			Console.WriteLine( $"{Path.GetFileName( path )}: {entries.Count} entries, {models} models, {count} 2D textures, {bytes} pixel bytes" );
		}
	}
}
