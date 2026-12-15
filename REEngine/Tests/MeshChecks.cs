using System;
using System.IO;
using REEngine;

static class MeshChecks
{
	static void Reject( byte[] data )
	{
		try { _ = new ReMesh( data ); }
		catch ( InvalidDataException ) { return; }
		throw new Exception( "Invalid geometry was accepted" );
	}

	internal static void Run()
	{
		var data = new byte[518];
		void Put( int offset, int value ) => BitConverter.GetBytes( value ).CopyTo( data, offset );
		Put( 0, 0x4853454d );
		Put( 4, 21041600 );
		Put( 8, data.Length );
		Put( 24, 128 );
		Put( 18, 2 );
		Put( 96, 400 );
		Put( 120, 408 );
		Put( 400, 1 );
		Put( 416, 432 );
		System.Text.Encoding.UTF8.GetBytes( "Paint" ).CopyTo( data, 432 );
		data[129] = 1;
		Put( 80, 320 );
		data[128] = 1;
		Put( 184, 192 );
		Put( 192, 208 );
		data[208] = 1;
		Put( 216, 224 );
		Put( 224, 240 );
		data[241] = 1;
		Put( 260, 3 );
		Put( 320, 384 );
		Put( 328, 448 );
		Put( 336, 512 );
		Put( 352, 60 );
		Put( 356, 6 );
		Put( 360, 2 );
		Put( 384, 12 << 16 );
		Put( 392, (8 << 16) | 1 );
		Put( 396, 36 );
		Put( 460, BitConverter.SingleToInt32Bits( 1 ) );
		Put( 476, BitConverter.SingleToInt32Bits( 1 ) );
		for ( int i = 0; i < 3; i++ ) data[486 + 8 * i] = 127;
		data[514] = 1;
		data[516] = 2;
		var mesh = new ReMesh( data );
		if ( mesh.Parts.Count != 1 || mesh.Parts[0] != ("Paint", 0, 3) )
			throw new Exception( "Material remap failed" );
		if ( mesh.Vertices.Count != 3 || mesh.Indices.Count != 3 || Math.Abs( mesh.Max.z - 19.685f ) > 0.001f )
			throw new Exception( "Triangle conversion failed" );
		// A backrest on either horizontal axis must face the sitter away from it.
		mesh.Min = new Vector3( -12, -12, -20 );
		mesh.Max = -mesh.Min;
		foreach ( var (back, yaw) in new[] { (Vector3.Forward, 180f), (Vector3.Backward, 0f),
			(Vector3.Left, -90f), (Vector3.Right, 90f) } )
		{
			mesh.Vertices.Clear();
			mesh.Vertices.Add( new Sandbox.Vertex( back * 12 + Vector3.Up * 20 ) );
			mesh.Vertices.Add( new Sandbox.Vertex( -back * 12 ) );
			if ( mesh.SeatYaw() != yaw ) throw new Exception( "Backrest direction failed" );
		}
		Reject( new byte[16] );
		data[516] = 3;
		Reject( data );
		data[516] = 2;
		Put( 336, int.MaxValue );
		Reject( data );
	}
}
