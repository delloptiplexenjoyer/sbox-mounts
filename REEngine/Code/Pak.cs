using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace REEngine
{
	// Plain KPKA 4.0 directories. Paths are stored as pairs of 32-bit hashes.
	internal sealed class PakEntry
	{
		public readonly string Archive;
		public readonly ulong Hash;
		public readonly long Offset;
		public readonly long Length;
		readonly long stored;
		readonly ulong codec;

		PakEntry( string archive, BinaryReader input )
		{
			Archive = archive;
			Hash = input.ReadUInt64();
			Offset = input.ReadInt64();
			stored = input.ReadInt64();
			Length = input.ReadInt64();
			codec = input.ReadUInt64() & 15;
			input.ReadUInt64(); // checksum
		}

		public static List<PakEntry> Index( string archive, Stream stream )
		{
			var entries = new List<PakEntry>();
			if ( !stream.CanSeek || stream.Length < 16 ) return entries;
			using var input = new BinaryReader( stream, System.Text.Encoding.UTF8, true );
			if ( input.ReadUInt32() != 0x414b504b || input.ReadUInt32() != 4 ) return entries;
			int count = input.ReadInt32();
			input.ReadUInt32();
			long end = 16L + count * 48L;
			if ( count < 0 || count > 2000000 || end > stream.Length ) return entries;

			for ( int i = 0; i < count; ++i )
			{
				var entry = new PakEntry( archive, input );
				if ( entry.Offset >= end && entry.stored > 0 && entry.Offset <= stream.Length - entry.stored )
					entries.Add( entry );
			}
			entries.Sort( ( a, b ) => a.Offset.CompareTo( b.Offset ) );
			return entries;
		}

		// Only inflate the requested prefix. A directory scan never expands an entire asset.
		public byte[] Read( Stream stream, int size )
		{
			if ( size < 1 || size > Length || size > 128 * 1024 * 1024 || codec > 1 ||
				Offset > stream.Length - stored || (codec == 0 && stored != Length) ) return null;

			stream.Position = Offset;
			var bytes = new byte[size];
			using var inflate = codec == 1
				? new DeflateStream( new Slice( stream, stored ), CompressionMode.Decompress )
				: null;
			Stream source = inflate ?? stream;
			int pos = 0;
			while ( pos < size )
			{
				int n = source.Read( bytes, pos, size - pos );
				if ( n == 0 ) return null;
				pos += n;
			}
			return bytes;
		}

		// Stop inflater read-ahead at the entry boundary, leaving the archive open.
		sealed class Slice : Stream
		{
			readonly Stream source;
			long remaining;
			public Slice( Stream source, long size ) { this.source = source; remaining = size; }
			public override int Read( byte[] data, int offset, int count )
			{
				int n = source.Read( data, offset, (int)Math.Min( remaining, count ) );
				remaining -= n;
				return n;
			}
			public override bool CanRead => true;
			public override bool CanSeek => false;
			public override bool CanWrite => false;
			public override long Length => throw new NotSupportedException();
			public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
			public override void Flush() { }
			public override long Seek( long offset, SeekOrigin origin ) => throw new NotSupportedException();
			public override void SetLength( long size ) => throw new NotSupportedException();
			public override void Write( byte[] data, int offset, int count ) => throw new NotSupportedException();
		}
	}
}
