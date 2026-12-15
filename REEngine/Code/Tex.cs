using System;
using Sandbox;

namespace REEngine
{
	internal sealed class Tex
	{
		public readonly int Width, Height, Offset, Size;
		public readonly ImageFormat Format;

		Tex( int width, int height, int offset, int size, ImageFormat format )
		{
			Width = width;
			Height = height;
			Offset = offset;
			Size = size;
			Format = format;
		}

		// Only standalone, single-image 2D TEX resources with a contiguous first mip.
		public static Tex Parse( byte[] data, long length )
		{
			if ( data == null || data.Length < 48 || BitConverter.ToUInt32( data, 0 ) != 0x00584554 ) return null;
			int version = BitConverter.ToInt32( data, 4 );
			int width = BitConverter.ToUInt16( data, 8 );
			int height = BitConverter.ToUInt16( data, 10 );
			if ( width == 0 || height == 0 || width > 16384 || height > 16384 ||
				BitConverter.ToUInt16( data, 12 ) != 1 ) return null;

			int table, mips;
			switch ( version )
			{
				case 10: case 11: case 190820018:
					if ( data[15] != 1 ) return null;
					table = 32;
					mips = data[14];
					break;
				case 28: case 30: case 34: case 35:
					if ( data[14] != 1 || data[15] % 16 != 0 ) return null;
					table = 40;
					mips = data[15] / 16;
					break;
				default: return null;
			}
			if ( mips < 1 || mips > 15 || data.Length < table + 16 ) return null;

			int block = 4, bytes;
			ImageFormat format;
			switch ( BitConverter.ToInt32( data, 16 ) )
			{
				case 28: case 29: block = 1; bytes = 4; format = ImageFormat.RGBA8888; break;
				case 71: case 72: bytes = 8; format = ImageFormat.DXT1; break;
				case 74: case 75: bytes = 16; format = ImageFormat.DXT3; break;
				case 77: case 78: bytes = 16; format = ImageFormat.DXT5; break;
				case 80: bytes = 8; format = ImageFormat.ATI1N; break;
				case 83: bytes = 16; format = ImageFormat.ATI2N; break;
				case 98: case 99: bytes = 16; format = ImageFormat.BC7; break;
				default: return null;
			}

			long offset = BitConverter.ToInt64( data, table );
			int pitch = ((width + block - 1) / block) * bytes;
			int size = pitch * ((height + block - 1) / block);
			if ( offset < table + mips * 16 || offset > Math.Min( length, 128L * 1024 * 1024 ) - size ||
				BitConverter.ToInt32( data, table + 8 ) != pitch ||
				BitConverter.ToInt32( data, table + 12 ) != size ) return null;

			return new Tex( width, height, (int)offset, size, format );
		}
	}
}
