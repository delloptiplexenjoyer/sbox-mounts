using System;
using System.Collections.Generic;
using Sandbox;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;
using static REEngine.ReMesh.HandSkin;

namespace REEngine
{
	internal sealed class HandRig
	{
		internal sealed class Source
		{
			internal HandClip Clip;
			internal Func<string, (ReMesh.HandSkin skin, Model model)> Build;
		}

		static readonly Dictionary<string, Source> sources = new( StringComparer.OrdinalIgnoreCase );

		internal static void Register( string path, Source source )
		{
			lock ( sources ) sources[path] = source;
		}

		internal static void Forget( string path )
		{
			lock ( sources ) sources.Remove( path );
		}

		internal static HandRig Create( ReHeldModel view )
		{
			if ( string.IsNullOrEmpty( view.RigPath ) || !view.Renderer.IsValid() ) return null;
			Source source;
			lock ( sources ) if ( !sources.TryGetValue( view.RigPath, out source ) ) return null;
			try { return new HandRig( view, source ); }
			catch ( Exception ex )
			{
				Sandbox.Internal.GlobalSystemNamespace.Log.Warning( $"RE hand rig unavailable {view.RigPath} {ex.Message}" );
				return null;
			}
		}

		readonly ReMesh.HandSkin right, left;
		readonly HandClip clip;
		readonly GameObject body, rightHand, leftHand;
		readonly V origin;
		readonly Vector3 grip;
		readonly Vector3 wrist = new Vector3( 14, -5, -5 );
		float started;
		int current;

		HandRig( ReHeldModel view, Source source )
		{
			clip = source.Clip;
			var pose = clip.Poses[0];
			origin = pose[clip.Anchor].Translation;
			body = view.Renderer.GameObject;
			// Center the grip between the thumb and knuckles instead of using a fixed
			// sideways offset from the index finger across different player poses.
			Vector3 Finger( string name ) => View( pose[clip.Bones[name]].Translation - origin ) * 39.370079f;
			var index = Finger( "R_IndexF2" );
			var thumb = Finger( "R_Thumb2" );
			var middle = Finger( "R_MiddleF1" );
			var center = new Vector3( (index.x + middle.x) * 0.5f, (thumb.y + middle.y) * 0.5f, index.z + 0.25f );
			grip = Rotation.FromYaw( 180 ) * view.MeshCenter + center;
			var r = source.Build( "R" );
			var l = source.Build( "L" );
			right = r.skin;
			left = l.skin;
			GameObject Attach( string name, Model model )
			{
				var obj = new GameObject( view.GameObject, true, name );
				obj.LocalPosition = wrist;
				obj.Components.Create<ModelRenderer>().Model = model;
				return obj;
			}
			rightHand = Attach( "Right hand", r.model );
			leftHand = Attach( "Left hand", l.model );
			Place();
			Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE hands ready {view.RigPath} frames={clip.Poses.Length}" );
		}

		internal static Rotation Turn( M motion ) => Rotation.LookAt(
			View( V.TransformNormal( V.UnitZ, motion ) ), View( V.TransformNormal( V.UnitY, motion ) ) );

		void Place()
		{
			rightHand.LocalPosition = wrist + View( right.Motion.Translation ) * 39.370079f;
			rightHand.LocalRotation = Turn( right.Motion );
			leftHand.LocalPosition = wrist + View( left.Motion.Translation ) * 39.370079f;
			leftHand.LocalRotation = Turn( left.Motion );
			body.LocalPosition = rightHand.LocalPosition + rightHand.LocalRotation * grip;
			body.LocalRotation = rightHand.LocalRotation * Rotation.FromYaw( 180 );
		}

		internal void Play()
		{
			started = Time.Now;
			current = -1;
		}

		internal void Advance()
		{
			if ( current == 0 ) return;
			int frame = Math.Max( 1, (int)((Time.Now - started) * 60) );
			if ( frame >= clip.Poses.Length ) frame = 0;
			if ( frame == current ) return;
			current = frame;
			var pose = clip.Poses[frame];
			right.Apply( pose, origin );
			left.Apply( pose, origin );
			Place();
		}
	}
}
