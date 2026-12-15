using System;
using System.Text;
using System.Collections.Generic;

namespace REEngine
{
	// MOTLIST 524 / MOT 492. Only uncompressed XYZ translations with byte frame indices.
	internal sealed class ReMotion
	{
		internal string Bone;
		internal Vector3[] Frames;
		internal Vector3[] Equip;
		int jointHash;

		internal static Vector3 Sample( Vector3[] frames, float seconds )
		{
			float f = seconds * 60;
			if ( frames == null || !(f >= 0 && f < frames.Length - 1) ) return Vector3.Zero;
			int i = (int)f;
			return frames[i] + (frames[i + 1] - frames[i]) * (f - i);
		}

		internal static bool Candidate( byte[] b ) => b != null && b.Length >= 56 &&
			BitConverter.ToInt32( b, 0 ) == 524 && BitConverter.ToInt32( b, 4 ) == 0x74736c6d &&
			BitConverter.ToInt32( b, 52 ) == 0x00700077;

		internal static ReMotion Read( byte[] b, out string id )
		{
			var fire = Find( b, out id, null );
			if ( fire != null ) fire.Equip = Find( b, out _, fire )?.Frames;
			return fire;
		}

		static ReMotion Find( byte[] b, out string id, ReMotion fire )
		{
			id = null;
			if ( !Candidate( b ) || b.Length > 524288 ) return null;
			int I( int at ) => BitConverter.ToInt32( b, at );
			int S( int at ) => BitConverter.ToUInt16( b, at );
			float F( int at ) => BitConverter.ToSingle( b, at );
			int Ptr( int start, int at, int bytes )
			{
				long p = BitConverter.ToInt64( b, at );
				return p >= 16 && p <= b.Length - bytes - start ? start + (int)p : -1;
			}
			string Name( int at )
			{
				if ( at < 0 ) return "";
				for ( int n = 0; n < 128 && at + n + 2 <= b.Length; n += 2 )
					if ( S( at + n ) == 0 ) return Encoding.Unicode.GetString( b, at, n );
				return "";
			}
			id = Name( Ptr( 0, 32, 2 ) );
			int count = I( 48 );
			if ( id.Length < 5 || count < 1 || count > 512 ) return null;
			int list = Ptr( 0, 16, count * 8 );
			if ( list < 0 ) return null;
			for ( int j = 0; j < count; j++ )
			{
				int a = Ptr( 0, list + j * 8, 128 );
				if ( a < 0 || I( a ) != 492 || I( a + 4 ) != 0x20746f6d || S( a + 120 ) != 60 ) continue;
				string clip = Name( Ptr( a, a + 88, 2 ) );
				if ( !clip.StartsWith( id + "_", StringComparison.OrdinalIgnoreCase ) ) continue;
				if ( fire == null ? !clip.EndsWith( "Shoot", StringComparison.OrdinalIgnoreCase ) :
					!clip.Contains( "_GetWep", StringComparison.OrdinalIgnoreCase ) ) continue;
				int header = Ptr( a, a + 16, 16 ), tracks = S( a + 114 );
				int table = Ptr( a, a + 24, tracks * 12 );
				if ( (fire == null && header < 0) || table < 0 || tracks > 512 ) continue;
				for ( int k = 0; k < tracks; k++ )
				{
					int row = table + k * 12, index = S( row );
					if ( index == 0 || index >= S( a + 112 ) || (b[row + 2] & 1) == 0 ) continue;
					// Later clips often omit the bone directory. Match the original track hash.
					string bone = fire?.Bone;
					if ( fire != null )
					{
						if ( fire.jointHash == 0 || I( row + 4 ) != fire.jointHash ) continue;
					}
					else
					{
						int bones = Ptr( a, header, (index + 1) * 80 );
						if ( bones < 0 ) continue;
						bone = Name( Ptr( a, bones + index * 80, 2 ) );
						if ( !bone.StartsWith( "_", StringComparison.Ordinal ) ) continue;
					}
					int t = I( row + 8 );
					if ( t < 128 || t > b.Length - a - 20 ) continue;
					t += a;
					int n = I( t + 4 ), time = I( t + 8 ), value = I( t + 12 );
					if ( I( t ) != 0x2000f2 || n < 2 || n > 256 || time < 128 || time > b.Length - a - n ||
						value < 128 || value > b.Length - a - n * 12 || b[a + time] != 0 ) continue;
					var frames = new List<Vector3> { Vector3.Zero };
					Vector3 Point( int p ) => new Vector3( -F( p + 8 ), -F( p ), F( p + 4 ) ) * 39.370079f;
					var origin = Point( a + value );
					for ( int i = 1; i < n; i++ )
					{
						int end = b[a + time + i], start = frames.Count - 1;
						var delta = Point( a + value + i * 12 ) - origin;
						if ( end <= start || !(delta.LengthSquared < 4096) ) return null;
						for ( int f = start + 1; f <= end; f++ )
							frames.Add( frames[start] + (delta - frames[start]) * ((float)(f - start) / (end - start)) );
					}
					return new ReMotion { Bone = bone, jointHash = I( row + 4 ), Frames = frames.ToArray() };
				}
			}
			return null;
		}
	}
}
