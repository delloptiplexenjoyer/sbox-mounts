using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Sandbox;

namespace REEngine
{
	// RE Engine 21041600. Only the first main LOD is used for static props.
	internal sealed partial class ReMesh
	{
		internal readonly List<Vertex> Vertices = new();
		internal readonly List<int> Indices = new();
		internal Vector3 Min, Max, Center;
		internal readonly List<(string Name, int Start, int Count)> Parts = new();
		internal readonly HashSet<string> Names = new( StringComparer.OrdinalIgnoreCase );
		readonly byte[] data;
		readonly Dictionary<int, int> remap = new();
		int weights, positions, normals, uv, faces, vertexCount, indexCount;

		static bool Fits( int offset, int size, int length ) =>
			offset >= 0 && size >= 0 && offset <= length - size;

		internal static bool Supported( byte[] header, long length ) =>
			header != null && header.Length >= 32 && length >= 192 && length <= 128 * 1024 * 1024 &&
			BitConverter.ToUInt32( header, 0 ) == 0x4853454d &&
			BitConverter.ToInt32( header, 4 ) == 21041600 && BitConverter.ToInt32( header, 8 ) == length &&
			BitConverter.ToInt64( header, 24 ) == 128;

		// Material node names often contain a useful prop label. Keep the archive key for uniqueness.
		internal static string Label( byte[] prefix )
		{
			if ( prefix == null || prefix.Length < 128 ) return "mesh";
			long table = BitConverter.ToInt64( prefix, 120 );
			if ( table < 128 || table > prefix.Length - 8 ) return "mesh";
			long name = BitConverter.ToInt64( prefix, (int)table );
			if ( name < 128 || name >= prefix.Length ) return "mesh";
			var result = new StringBuilder();
			for ( int i = (int)name; i < prefix.Length && result.Length < 42 && prefix[i] != 0; i++ )
			{
				char c = (char)prefix[i];
				if ( c < 128 && char.IsLetterOrDigit( c ) ) result.Append( char.ToLowerInvariant( c ) );
				else if ( result.Length > 0 && result[result.Length - 1] != '_' ) result.Append( '_' );
			}
			return result.Length == 0 ? "mesh" : result.ToString().TrimEnd( '_' );
		}

		static void Require( bool valid )
		{
			if ( !valid ) throw new InvalidDataException( "Invalid RE mesh range or layout" );
		}

		int Pointer( int at, int bytes )
		{
			Require( Fits( at, 8, data.Length ) );
			long value = BitConverter.ToInt64( data, at );
			Require( value >= 128 && value <= data.Length - bytes );
			return (int)value;
		}

		int Int( int at ) => BitConverter.ToInt32( data, at );
		int Short( int at ) => BitConverter.ToUInt16( data, at );

		internal ReMesh( byte[] bytes )
		{
			Require( Supported( bytes, bytes?.Length ?? 0 ) );
			data = bytes;
			ReadBuffers();
			Require( data[128] > 0 );
			int lod = Pointer( Pointer( 184, 8 ), 16 );
			int groups = data[lod];
			int list = Pointer( lod + 8, groups * 8 );
			for ( int g = 0; g < groups; ++g )
			{
				int group = Pointer( list + g * 8, 16 );
				int parts = data[group + 1];
				Require( Fits( group + 16, parts * 24, data.Length ) );
				for ( int p = 0; p < parts; ++p ) ReadPart( group + 16 + p * 24 );
			}
			Require( Vertices.Count >= 3 && Indices.Count >= 3 );
			// Some assets have world-space pivots. Center the prop and its physics together.
			var center = Center = (Min + Max) * 0.5f;
			for ( int i = 0; i < Vertices.Count; i++ )
			{
				var vertex = Vertices[i];
				vertex.Position -= center;
				Vertices[i] = vertex;
			}
			Min -= center;
			Max -= center;
		}

		void ReadBuffers()
		{
			int header = Pointer( 80, 64 );
			int count = Short( header + 40 );
			Require( count >= 2 && count <= 32 );
			int elements = Pointer( header, count * 8 );
			int start = Pointer( header + 8, 12 );
			faces = Pointer( header + 16, 6 );
			int size = Int( header + 32 );
			int faceSize = Int( header + 36 );
			Require( Fits( start, size, faces ) && Fits( faces, faceSize, data.Length ) );
			indexCount = faceSize / 2;
			int positionEnd = start + size;
			for ( int i = 0; i < count; i++ )
			{
				int desc = elements + i * 8;
				int kind = Short( desc ), stride = Short( desc + 2 ), offset = Int( desc + 4 );
				Require( Fits( offset, stride, size ) );
				if ( kind == 0 && stride == 12 ) positions = start + offset;
				if ( kind == 1 && stride == 8 ) normals = start + offset;
				if ( kind == 4 && stride == 16 ) weights = start + offset;
				if ( kind == 2 && stride == 4 ) uv = start + offset;
				if ( offset > 0 ) positionEnd = Math.Min( positionEnd, start + offset );
			}
			Require( positions == start && normals > start );
			vertexCount = (positionEnd - start) / 12;
			Require( vertexCount > 0 && Fits( normals, vertexCount * 8, start + size ) &&
				(uv == 0 || Fits( uv, vertexCount * 4, start + size )) );
		}

		string SlotName( int slot )
		{
			long remapTable = BitConverter.ToInt64( data, 96 );
			long names = BitConverter.ToInt64( data, 120 );
			if ( slot >= data[129] || remapTable < 128 || remapTable > data.Length - 2 * (slot + 1) ) return null;
			int node = Short( (int)remapTable + 2 * slot );
			if ( node >= Short( 18 ) || names < 128 || names > data.Length - 8 * (node + 1) ) return null;
			long start = BitConverter.ToInt64( data, (int)names + node * 8 );
			if ( start < 128 || start >= data.Length ) return null;
			int end = Array.IndexOf( data, (byte)0, (int)start, Math.Min( 512, data.Length - (int)start ) );
			return end <= start ? null : Encoding.UTF8.GetString( data, (int)start, end - (int)start );
		}

		void ReadPart( int part )
		{
			int count = Int( part + 4 ), first = Int( part + 8 ), baseVertex = Int( part + 12 );
			Require( count % 3 == 0 && Fits( first, count, indexCount ) &&
				baseVertex >= 0 && baseVertex < vertexCount && count <= 3000000 - Indices.Count );
			if ( count == 0 ) return;
			string name = SlotName( data[part] );
			if ( name != null ) Names.Add( name );
			Parts.Add( (name, Indices.Count, count) );
			for ( int i = 0; i < count; i += 3 )
			{
				int at = faces + (first + i) * 2;
				Indices.Add( VertexIndex( baseVertex + Short( at ) ) );
				Indices.Add( VertexIndex( baseVertex + Short( at + 2 ) ) );
				Indices.Add( VertexIndex( baseVertex + Short( at + 4 ) ) );
			}
		}

		Vector3 Direction( int at ) => new Vector3( -(sbyte)data[at + 2], -(sbyte)data[at], (sbyte)data[at + 1] ).Normal;

		int VertexIndex( int index )
		{
			if ( remap.TryGetValue( index, out var existing ) ) return existing;
			Require( index < vertexCount && Vertices.Count < 1000000 );
			int p = positions + index * 12, n = normals + index * 8;
			var point = new Vector3( -BitConverter.ToSingle( data, p + 8 ), -BitConverter.ToSingle( data, p ),
				BitConverter.ToSingle( data, p + 4 ) ) * 39.370079f;
			Require( point.LengthSquared < 1e12f );
			if ( Vertices.Count == 0 ) Min = Max = point;
			Min = Vector3.Min( Min, point );
			Max = Vector3.Max( Max, point );
			var vertex = new Vertex( point );
			vertex.Normal = Direction( n );
			vertex.Tangent = new Vector4( Direction( n + 4 ), (sbyte)data[n + 7] < 0 ? -1 : 1 );
			if ( uv != 0 )
			{
				int t = uv + index * 4;
				vertex.TexCoord0 = new Vector4( (float)BitConverter.ToHalf( data, t ), (float)BitConverter.ToHalf( data, t + 2 ), 0, 0 );
			}
			remap.Add( index, Vertices.Count );
			Vertices.Add( vertex );
			return Vertices.Count - 1;
		}

		// The backrest occupies one edge above the seat. Use its bounds to avoid
		// bias from uneven tessellation. Symmetric stools keep their authored yaw.
		internal float SeatYaw()
		{
			var low = Max;
			var high = Min;
			foreach ( var vertex in Vertices )
			{
				if ( vertex.Position.z < Max.z * 0.85f ) continue;
				low = Vector3.Min( low, vertex.Position );
				high = Vector3.Max( high, vertex.Position );
			}
			float x = (low.x + high.x) / Math.Max( 0.01f, 2 * Max.x );
			float y = (low.y + high.y) / Math.Max( 0.01f, 2 * Max.y );
			if ( Math.Max( Math.Abs( x ), Math.Abs( y ) ) < 0.2f ) return 0;
			if ( Math.Abs( y ) > Math.Abs( x ) ) return y > 0 ? -90 : 90;
			return x > 0 ? 180 : 0;
		}

		// Split rigid triangles by the dominant joint. Preserve material ranges on both pieces.
		internal bool SelectRigid( string bone, bool moving )
		{
			if ( weights == 0 || !Fits( weights, vertexCount * 16, faces ) ) return false;
			int sk = Pointer( 48, 48 ), count = Int( sk + 4 );
			if ( count < 1 || count > 256 || !Fits( sk + 48, 2 * count, data.Length ) ) return false;
			int nodes = Short( 18 ), names = Pointer( 120, nodes * 8 );
			if ( Int( sk ) < 1 || Int( sk ) > 4096 ) return false;
			int ids = Pointer( 104, 2 * Int( sk ) );
			int slot = -1;
			for ( int i = 0; i < count; ++i )
			{
				int joint = Short( sk + 48 + 2 * i );
				if ( joint >= Int( sk ) ) return false;
				int node = Short( ids + 2 * joint );
				if ( node >= nodes ) return false;
				int at = Pointer( names + 8 * node, 1 );
				if ( Fits( at, bone.Length + 1, data.Length ) && data[at + bone.Length] == 0 &&
					Encoding.ASCII.GetString( data, at, bone.Length ) == bone ) slot = i;
			}
			if ( slot < 0 ) return false;
			var mask = new bool[Vertices.Count];
			foreach ( var pair in remap )
			{
				int at = weights + pair.Key * 16;
				mask[pair.Value] = data[at] == slot && data[at + 8] >= 128;
			}
			var indices = new List<int>();
			var parts = new List<(string, int, int)>();
			foreach ( var part in Parts )
			{
				int start = indices.Count;
				for ( int i = part.Start; i < part.Start + part.Count; i += 3 )
				{
					bool selected = mask[Indices[i]] && mask[Indices[i + 1]] && mask[Indices[i + 2]];
					if ( selected != moving ) continue;
					indices.Add( Indices[i] );
					indices.Add( Indices[i + 1] );
					indices.Add( Indices[i + 2] );
				}
				if ( indices.Count > start ) parts.Add( (part.Name, start, indices.Count - start) );
			}
			if ( indices.Count == 0 || indices.Count == Indices.Count ) return false;
			Indices.Clear();
			Indices.AddRange( indices );
			Parts.Clear();
			Parts.AddRange( parts );
			return true;
		}

		internal Model Build( Func<string, ICollection<string>, string> resolve, Func<string, Material> bind, Mesh dynamicMesh = null )
		{
			var fallback = Material.Load( "materials/dev/gray_75.vmat" );
			var mesh = dynamicMesh ?? new Mesh();
			mesh.CreateVertexBuffer<Vertex>( Vertices.Count, Vertices );
			mesh.CreateIndexBuffer( Indices.Count, Indices );
			foreach ( var part in Parts )
			{
				string path = resolve( part.Name, Names );
				var material = path == null ? null : bind( path );
				mesh.AddSubMesh( material ?? fallback, part.Start, part.Count );
			}
			if ( dynamicMesh != null )
			{
				mesh.Bounds = new BBox( Vector3.One * -64, Vector3.One * 64 );
				return Model.Builder.AddMesh( mesh ).Create();
			}
			mesh.Bounds = new BBox( Min, Max );
			var halfSize = Vector3.Max( Max, new Vector3( 0.25f ) );
			return Model.Builder.AddMesh( mesh ).AddCollisionBox( halfSize, Vector3.Zero ).Create();
		}
	}
}
