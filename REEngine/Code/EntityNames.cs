using System;
using System.Collections.Generic;
using System.Text;

namespace REEngine
{
	// Read only the shared resource tables. No game scripts or serialized components are run.
	internal sealed class EntityNames
	{
		internal readonly Dictionary<ulong, string> Environments = new();
		readonly Dictionary<ulong, string> names = new();
		readonly HashSet<string> seen = new( StringComparer.OrdinalIgnoreCase );
		internal string Find( ulong key, string fallback ) => names.TryGetValue( key, out var name ) ? name : fallback;

		internal static bool Supported( byte[] header ) => header != null && header.Length >= 56 &&
			(BitConverter.ToUInt32( header, 0 ) == 0x004e4353 || BitConverter.ToUInt32( header, 0 ) == 0x00424650);

		internal void Read( byte[] data )
		{
			if ( !Supported( data ) ) return;
			int count = BitConverter.ToInt32( data, 8 );
			long table = BitConverter.ToInt64( data, 32 );
			if ( count < 1 || count > 65536 || table < 56 || table > data.Length - count * 8 ) return;
			for ( int i = 0; i < count; i++ )
			{
				long offset = BitConverter.ToInt64( data, (int)table + i * 8 );
				if ( offset < table + count * 8 || offset >= data.Length ) continue;
				int start = (int)offset;
				for ( int end = start; end < data.Length - 1 && end - start <= 1024; end += 2 )
				{
					if ( data[end] != 0 || data[end + 1] != 0 ) continue;
					if ( end - start < 12 || data[end - 10] != '.' ) break;
					string path = Encoding.Unicode.GetString( data, start, end - start ).Replace( '\\', '/' ).TrimStart( '/' );
					if ( !path.EndsWith( ".mesh", StringComparison.OrdinalIgnoreCase ) || !seen.Add( path ) ) break;
					int first = path.LastIndexOf( '/' ) + 1;
					string name = path.Substring( first, path.Length - first - 5 );
					foreach ( var suffix in new[] { ".220128762", ".2109148288", ".2101050001", ".1808312334" } )
					{
						ulong key = Materials.Key( "natives/stm/" + path + suffix );
						names[key] = name;
						if ( path.StartsWith( "Environment/mesh/", StringComparison.OrdinalIgnoreCase ) )
							Environments[key] = name;
					}
					break;
				}
			}
		}
	}
}
