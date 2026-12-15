using System;
using System.Text;
using Sandbox;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;

namespace REEngine
{
	internal sealed partial class ReMesh
	{
		internal sealed class HandSkin
		{
			readonly ReMesh mesh;
			readonly int anchor;
			readonly M inverseRest;
			internal M Motion { get; private set; } = M.Identity;
			readonly int[] source, joints;
			readonly M[] inverse, palette;
			readonly Vertex[] rest;
			internal Mesh Buffer;

			internal HandSkin( ReMesh mesh, HandClip clip, string side )
			{
				this.mesh = mesh;
				anchor = side == "R" ? clip.Anchor : clip.Bones["L_Hand"];
				Require( M.Invert( clip.Poses[0][anchor], out inverseRest ) );
				Require( mesh.weights > 0 && Fits( mesh.weights, mesh.vertexCount * 16, mesh.faces )
					&& mesh.vertexCount <= 60000 && clip.Bones.ContainsKey( side + "_Hand" ) );
				int sk = mesh.Pointer( 48, 48 ), count = mesh.Int( sk ), slots = mesh.Int( sk + 4 );
				Require( count > 0 && count <= 512 && slots > 0 && slots <= 256 &&
					Fits( sk + 48, slots * 2, mesh.data.Length ) );
				int hierarchy = mesh.Pointer( sk + 16, count * 16 );
				int inv = mesh.Pointer( sk + 40, count * 64 );
				int ids = mesh.Pointer( 104, count * 2 ), names = mesh.Pointer( 120, mesh.Short( 18 ) * 8 );
				var ancestors = new int[count];
				bool wrist = false;
				for ( int i = 0; i < count; i++ )
				{
					int node = mesh.Short( ids + i * 2 );
					Require( node < mesh.Short( 18 ) );
					int at = mesh.Pointer( names + 8 * node, 1 );
					int end = Array.IndexOf( mesh.data, (byte)0, at, Math.Min( 128, mesh.data.Length - at ) );
					Require( end > at );
					string name = Encoding.ASCII.GetString( mesh.data, at, end - at );
					if ( name == side + "_Hand" ) wrist = true;
					if ( clip.Bones.ContainsKey( name ) ) ancestors[i] = i;
					else
					{
						int parent = mesh.Short( hierarchy + 16 * i + 2 );
						Require( parent < i );
						ancestors[i] = ancestors[parent];
					}
				}
				Require( wrist );
				joints = new int[slots];
				inverse = new M[slots];
				palette = new M[slots];
				for ( int i = 0; i < slots; i++ )
				{
					int bone = mesh.Short( sk + 48 + i * 2 );
					Require( bone < count );
					bone = ancestors[bone];
					int at = mesh.Pointer( names + 8 * mesh.Short( ids + bone * 2 ), 1 );
					string name = Encoding.ASCII.GetString( mesh.data, at, Array.IndexOf( mesh.data, (byte)0, at ) - at );
					joints[i] = clip.Bones[name];
					float F( int k )
					{
						float v = BitConverter.ToSingle( mesh.data, inv + 64 * bone + 4 * k );
						Require( Math.Abs( v ) < 10 );
						return v;
					}
					inverse[i] = new M( F(0), F(1), F(2), 0, F(4), F(5), F(6), 0, F(8), F(9), F(10), 0, F(12), F(13), F(14), 1 );
				}
				rest = mesh.Vertices.ToArray();
				source = new int[rest.Length];
				foreach ( var pair in mesh.remap )
				{
					int p = source[pair.Value] = mesh.weights + pair.Key * 16;
					int sum = 0;
					for ( int j = 0; j < 8; j++ )
					{
						int w = mesh.data[p + j + 8];
						if ( w > 0 ) Require( mesh.data[p + j] < slots );
						sum += w;
					}
					Require( sum >= 250 && sum <= 260 );
				}
			}

			static V Original( Vector3 p ) => new V( -p.y, p.z, -p.x );
			internal static Vector3 View( V p ) => new Vector3( p.Z, p.X, p.Y );

			internal static M RelativeMotion( M inverseRest, M anchorPose, V origin ) =>
				M.CreateTranslation( origin ) * inverseRest * anchorPose * M.CreateTranslation( -origin );

			internal void Apply( M[] pose, V origin )
			{
				// Move the renderer with the wrist. Keep only relative deformation in the buffer.
				// The mesh origin is the initial right-hand anchor for both sides.
				Motion = RelativeMotion( inverseRest, pose[anchor], origin );
				Require( M.Invert( Motion, out var undo ) );
				var local = M.CreateTranslation( -origin ) * undo;
				for ( int i = 0; i < joints.Length; i++ ) palette[i] = inverse[i] * pose[joints[i]] * local;
				for ( int i = 0; i < rest.Length; i++ )
				{
					int p = source[i];
					var v = rest[i];
					M skin = default;
					int sum = 0;
					for ( int j = 0; j < 8; j++ )
					{
						int weight = mesh.data[p + j + 8];
						if ( weight == 0 ) continue;
						sum += weight;
						skin += palette[mesh.data[p + j]] * weight;
					}
					skin *= 1f / sum;
					var point = Original( v.Position + mesh.Center ) / 39.370079f;
					v.Position = View( V.Transform( point, skin ) ) * 39.370079f;
					v.Normal = View( V.TransformNormal( Original( v.Normal ), skin ) ).Normal;
					var tan = new Vector3( v.Tangent.x, v.Tangent.y, v.Tangent.z );
					v.Tangent = new Vector4( View( V.TransformNormal( Original( tan ), skin ) ).Normal, v.Tangent.w );
					mesh.Vertices[i] = v;
				}
				Buffer?.SetVertexBufferData( mesh.Vertices, 0 );
			}
		}
	}
}
