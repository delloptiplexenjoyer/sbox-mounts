using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;
using Q = System.Numerics.Quaternion;

namespace REEngine
{
	// MOTLIST 524 shares the first motion's hierarchy with subsequent MOT 492 clips.
	internal sealed class HandClip
	{
		internal readonly Dictionary<string, int> Bones = new( StringComparer.Ordinal );
		internal M[][] Poses;
		internal int Anchor => Bones["R_Wep"];

		internal static bool Candidate( byte[] b ) => b != null && b.Length >= 56 &&
			BitConverter.ToInt32( b, 0 ) == 524 && BitConverter.ToInt32( b, 4 ) == 0x74736c6d &&
			BitConverter.ToInt32( b, 52 ) == 0x006c0070;

		internal static HandClip Read( byte[] b, out string key )
		{
			key = null;
			if ( !Candidate( b ) || b.Length > 524288 ) return null;
			try { return new Reader( b ).Parse( out key ); }
			catch ( InvalidDataException ) { return null; }
		}

		sealed class Reader
		{
			readonly byte[] b;
			internal Reader( byte[] bytes ) { b = bytes; }
			static void Check( bool ok ) { if ( !ok ) throw new InvalidDataException(); }
			int At( int start, long offset, int bytes )
			{
				Check( offset >= 0 && offset <= b.Length - start - bytes );
				return start + (int)offset;
			}
			int Ptr( int start, int at, int bytes ) => At( start, BitConverter.ToInt64( b, at ), bytes );
			int I( int p ) => BitConverter.ToInt32( b, p );
			int S( int p ) => BitConverter.ToUInt16( b, p );
			float F( int p )
			{
				float value = BitConverter.ToSingle( b, p );
				Check( Math.Abs( value ) < 1000 );
				return value;
			}
			V Vec( int p ) => new V( F( p ), F( p + 4 ), F( p + 8 ) );
			string Name( int p )
			{
				for ( int n = 0; n < 160 && p + n <= b.Length - 2; n += 2 )
					if ( S( p + n ) == 0 ) return Encoding.Unicode.GetString( b, p, n );
				throw new InvalidDataException();
			}

			// Some DLC clips append auxiliary channels after the complete player skeleton.
			bool TrackCountValid( int clip )
			{
				int count = S( clip + 114 );
				if ( count == 61 ) return true;
				if ( count != 65 ) return false;
				int table = Ptr( clip, clip + 24, count * 12 );
				for ( int i = 61; i < count; i++ )
				{
					int row = table + i * 12;
					if ( (uint)I( row + 4 ) != (i % 2 == 1 ? 0x98586f63u : 0xabb4fb8eu) ) return false;
				}
				return true;
			}

			internal HandClip Parse( out string key )
			{
				key = Name( Ptr( 0, 32, 2 ) );
				if ( !key.StartsWith( "pl0000_", StringComparison.OrdinalIgnoreCase ) &&
					!key.Equals( "pl1000_ShotgunA", StringComparison.OrdinalIgnoreCase ) ) return null;
				key = key.Substring( 7 );
				int count = I( 48 );
				Check( count > 0 && count <= 512 );
				int list = Ptr( 0, 16, count * 8 ), skeleton = -1, clip = -1;
				for ( int j = 0; j < count; j++ )
				{
					int a = Ptr( 0, list + 8 * j, 128 );
					if ( a == 0 || I( a ) != 492 || I( a + 4 ) != 0x20746f6d || S( a + 112 ) != 61 ) continue;
					if ( skeleton < 0 ) skeleton = a;
					string name = Name( Ptr( a, a + 88, 2 ) ).Replace( "_", "" );
					if ( !name.Contains( "AimShoot", StringComparison.OrdinalIgnoreCase ) ) continue;
					clip = a;
					break;
				}
				if ( clip < 0 ) return null;
				int header = Ptr( skeleton, skeleton + 16, 16 );
				int bones = Ptr( skeleton, header, 61 * 80 );
				int length = (int)F( clip + 96 ) + 1;
				Check( length > 1 && length <= 256 && S( clip + 120 ) == 60 );
				var result = new HandClip { Poses = new M[length][] };
				var parents = new int[61];
				var offsets = new V[61];
				var rotations = new Q[61][];
				for ( int i = 0; i < 61; i++ )
				{
					int row = bones + i * 80;
					string name = Name( Ptr( skeleton, row, 2 ) );
					Check( result.Bones.TryAdd( name, i ) );
					int parent = Ptr( skeleton, row + 8, 1 );
					parents[i] = parent == skeleton ? -1 : (parent - bones) / 80;
					Check( parent == skeleton || (parent >= bones && (parent - bones) % 80 == 0 && parents[i] < i) );
					offsets[i] = Vec( row + 32 );
				}
				Check( result.Bones.ContainsKey( "R_Wep" ) && result.Bones.ContainsKey( "R_Hand" ) &&
					result.Bones.ContainsKey( "L_Hand" ) && TrackCountValid( clip ) );
				int table = Ptr( clip, clip + 24, 61 * 12 );
				for ( int i = 0; i < 61; i++ )
				{
					int row = table + i * 12, id = S( row );
					Check( id < 61 && rotations[id] == null && (b[row + 2] & 2) != 0 );
					int track = At( clip, I( row + 8 ), 20 );
					if ( (b[row + 2] & 1) != 0 )
					{
						Check( I( track ) == 0x2000f2 && I( track + 4 ) == 1 );
						offsets[id] = Vec( At( clip, I( track + 12 ), 12 ) );
						track = At( track, 20, 20 );
					}
					rotations[id] = Decode( clip, track, length );
				}
				for ( int f = 0; f < length; f++ )
				{
					var pose = result.Poses[f] = new M[61];
					for ( int i = 0; i < 61; i++ )
					{
						pose[i] = M.CreateFromQuaternion( rotations[i][f] );
						pose[i].Translation = offsets[i];
						if ( parents[i] >= 0 ) pose[i] *= pose[parents[i]];
					}
				}
				return result;
			}

			Q[] Decode( int a, int t, int length )
			{
				int fmt = I( t ), n = I( t + 4 );
				Check( n > 0 && n <= 256 );
				int stride = fmt switch
				{
					0x2c0112 => 12, 0x240112 or 0x241112 or 0x242112 or 0x243112 => 4,
					0x230112 => 3, 0x220112 or 0x222112 => 2, _ => throw new InvalidDataException()
				};
				int times = At( a, I( t + 8 ), n ), values = At( a, I( t + 12 ), stride * n );
				int bounds = At( a, I( t + 16 ), stride < 12 ? (fmt == 0x222112 ? 8 : 28) : 0 );
				var frames = new Q[length];
				int previous = -1;
				for ( int i = 0; i < n; i++ )
				{
					int frame = n == 1 ? 0 : b[times + i], p = values + i * stride;
					Check( frame > previous && frame < length && (i != 0 || frame == 0) );
					V xyz;
					if ( fmt == 0x2c0112 ) xyz = Vec( p );
					else if ( fmt == 0x222112 ) xyz = V.UnitY * (F( bounds + 4 ) + F( bounds ) * S( p ) / 65535f);
					else if ( (fmt & 0x3000) != 0 )
						xyz = ((fmt & 0x3000) == 0x1000 ? V.UnitX : (fmt & 0x3000) == 0x2000 ? V.UnitY : V.UnitZ) * F( p );
					else
					{
						int bits = stride == 4 ? 10 : stride == 3 ? 8 : 5;
						int packed = stride == 4 ? I( p ) : stride == 3 ? S( p ) | b[p + 2] << 16 : S( p );
						int mask = (1 << bits) - 1;
						var unit = new V( packed & mask, (packed >> bits) & mask, (packed >> (2 * bits)) & mask ) / mask;
						xyz = Vec( bounds + 16 ) + unit * Vec( bounds );
					}
					Check( xyz.LengthSquared() < 1.02f );
					var rot = Q.Normalize( new Q( xyz, MathF.Sqrt( Math.Max( 0, 1 - xyz.LengthSquared() ) ) ) );
					frames[frame] = rot;
					for ( int j = previous + 1; j < frame; j++ )
						frames[j] = Q.Slerp( frames[previous], rot, (float)(j - previous) / (frame - previous) );
					previous = frame;
				}
				for ( int f = previous + 1; f < length; f++ ) frames[f] = frames[previous];
				return frames;
			}
		}
	}
}
