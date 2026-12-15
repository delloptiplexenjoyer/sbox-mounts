using System;
using System.Collections.Generic;
using System.Text;

namespace REEngine
{
	// The RE7 RT MDF layout uses 80-byte material records and 32-byte texture bindings.
	internal sealed class Materials
	{
		readonly Materials parent;
		readonly Dictionary<ulong, string> textures = new();
		readonly Dictionary<string, List<Dictionary<string, string>>> byName = new( StringComparer.OrdinalIgnoreCase );

		internal Materials( Materials parent = null ) { this.parent = parent; }

		internal void AddTexture( ulong key, string path ) => textures[key] = path;

		string Lookup( ulong key ) => textures.TryGetValue( key, out var path ) ? path : parent?.Lookup( key );

		// KPKA combines lower and uppercase MurmurHash3 x86-32 hashes over UTF-16LE.
		internal static ulong Key( string path ) =>
			Hash( path.ToLowerInvariant() ) | ((ulong)Hash( path.ToUpperInvariant() ) << 32);

		static uint Hash( string text )
		{
			unchecked
			{
				uint h = uint.MaxValue;
				for ( int i = 0; i < text.Length; i += 2 )
				{
					bool pair = i + 1 < text.Length;
					uint k = text[i];
					if ( pair ) k |= (uint)text[i + 1] << 16;
					k *= 0xcc9e2d51;
					h ^= ((k << 15) | (k >> 17)) * 0x1b873593;
					if ( pair ) h = ((h << 13) | (h >> 19)) * 5 + 0xe6546b64;
				}
				h ^= (uint)text.Length * 2;
				h = (h ^ (h >> 16)) * 0x85ebca6b;
				h = (h ^ (h >> 13)) * 0xc2b2ae35;
				return h ^ (h >> 16);
			}
		}

		string Resolve( string path )
		{
			if ( string.IsNullOrEmpty( path ) ) return null;
			path = path.Replace( '\\', '/' ).TrimStart( '/' );
			if ( !path.EndsWith( ".tex", StringComparison.OrdinalIgnoreCase ) ) return null;
			string file = path + ".35";
			return Lookup( Key( "natives/stm/streaming/" + file ) ) ?? Lookup( Key( "natives/stm/" + file ) );
		}

		internal static bool IsMdf( byte[] data ) => data != null && data.Length >= 16 &&
			BitConverter.ToUInt32( data, 0 ) == 0x0046444d && BitConverter.ToUInt16( data, 4 ) == 1;

		static string Text( byte[] data, int field )
		{
			long offset = BitConverter.ToInt64( data, field );
			if ( offset < 16 || offset >= data.Length ) return null;
			int start = (int)offset;
			for ( int end = start; end < data.Length - 1 && end - start <= 1024; end += 2 )
				if ( data[end] == 0 && data[end + 1] == 0 )
					return Encoding.Unicode.GetString( data, start, end - start );
			return null;
		}

		internal void AddMdf( byte[] data )
		{
			if ( !IsMdf( data ) ) return;
			int count = BitConverter.ToUInt16( data, 6 );
			if ( count > 256 || 16 + count * 80 > data.Length ) return;
			var set = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			for ( int i = 0; i < count; i++ )
			{
				int at = 16 + i * 80;
				string name = Text( data, at );
				int slots = BitConverter.ToInt32( data, at + 20 );
				long table = BitConverter.ToInt64( data, at + 48 );
				if ( string.IsNullOrEmpty( name ) || slots < 0 || slots > 128 ||
					table < 16 || table > data.Length - slots * 32 ) continue;
				set[name] = null;
				for ( int j = 0; j < slots; j++ )
				{
					int slot = (int)table + j * 32;
					string type = Text( data, slot );
					if ( type != "BaseMetalMap" && type != "BaseMap" ) continue;
					var path = Resolve( Text( data, slot + 16 ) );
					if ( path == null ) continue;
					set[name] = path;
					break;
				}
			}
			foreach ( var pair in set )
			{
				if ( pair.Value == null ) continue;
				if ( !byName.TryGetValue( pair.Key, out var choices ) )
					byName[pair.Key] = choices = new();
				choices.Add( set );
			}
		}

		// Prefer definitions sharing the other material names on this mesh.
		// An unresolved tie between different colors is safer left neutral.
		internal string Match( string name, ICollection<string> names )
		{
			if ( string.IsNullOrEmpty( name ) ) return null;
			if ( !byName.TryGetValue( name, out var choices ) ) return parent?.Match( name, names );
			int best = -1;
			string result = null;
			foreach ( var set in choices )
			{
				int score = 0;
				foreach ( var other in names ) if ( set.ContainsKey( other ) ) score++;
				if ( score > best ) { result = set[name]; best = score; }
				else if ( score == best && result != set[name] ) result = null;
			}
			return result;
		}
	}
}
