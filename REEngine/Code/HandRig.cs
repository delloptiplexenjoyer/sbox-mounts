using System;
using System.Collections.Generic;
using Sandbox;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;
using static REEngine.ReMesh.HandSkin;

namespace REEngine
{
	// Convert authored wrist-relative positions to Sandbox's palm-centered hold_r.
	// No custom character mesh or secondary camera model is instantiated.
	internal static class HandRig
	{
		static readonly Dictionary<string, Vector3> offsets = new( StringComparer.OrdinalIgnoreCase );

		internal static void Register( string path, HandClip clip, Vector3 pivot )
		{
			var pose = clip.Poses[0];
			if ( !clip.Bones.TryGetValue( "R_MiddleF1", out int middle ) ||
				!clip.Bones.TryGetValue( "R_Thumb2", out int thumb ) ||
				!clip.Bones.TryGetValue( "R_MiddleF2", out int curled ) ) return;
			Vector3 Point( int bone ) => View( pose[bone].Translation - pose[clip.Anchor].Translation ) * 39.370079f;
			var palm = Palm( Point( middle ), Point( thumb ), Point( curled ) );
			lock ( offsets ) offsets[path] = pivot - palm;
		}

		internal static Vector3 Palm( Vector3 middle, Vector3 thumb, Vector3 curled ) =>
			(middle + thumb + curled) / 3;

		internal static Vector3 Offset( string path, Vector3 center, Vector3 fallback )
		{
			lock ( offsets ) return offsets.TryGetValue( path, out var pivot ) ? GripOffset( center, pivot ) : fallback;
		}

		internal static void Forget( string path )
		{
			lock ( offsets ) offsets.Remove( path );
		}

		internal static Vector3 GripOffset( Vector3 meshCenter, Vector3 pivot ) =>
			Rotation.FromYaw( 180 ) * meshCenter + pivot;

		internal static Rotation Turn( M motion ) => Rotation.LookAt(
			View( V.TransformNormal( V.UnitZ, motion ) ), View( V.TransformNormal( V.UnitY, motion ) ) );

	}
}
