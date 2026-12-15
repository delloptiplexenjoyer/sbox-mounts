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
		readonly GameObject body;
		readonly V origin;
		readonly M inverse;
		readonly Vector3 grip;
		readonly Vector3 wrist = new Vector3( 14, -5, -5 );
		float started;
		int current;

		HandRig( ReHeldModel view, Source source )
		{
			clip = source.Clip;
			var pose = clip.Poses[0];
			origin = pose[clip.Anchor].Translation;
			if ( !M.Invert( pose[clip.Anchor], out inverse ) ) throw new InvalidOperationException();
			body = view.Renderer.GameObject;
			// Restore the pivot lost when centering the prop. Estimate the grip from the
			// first pose's index finger because PAK mesh entries lack scene constraints.
			var index = View( pose[clip.Bones["R_IndexF2"]].Translation - origin ) * 39.370079f;
			grip = Rotation.FromYaw( 180 ) * view.MeshCenter + index + new Vector3( -0.55f, 0.65f, 0.45f );
			var r = source.Build( "R" );
			var l = source.Build( "L" );
			right = r.skin;
			left = l.skin;
			void Attach( string name, Model model )
			{
				var obj = new GameObject( view.GameObject, true, name );
				obj.LocalPosition = wrist;
				obj.Components.Create<ModelRenderer>().Model = model;
			}
			Attach( "Right hand", r.model );
			Attach( "Left hand", l.model );
			Place( pose );
			Sandbox.Internal.GlobalSystemNamespace.Log.Info( $"RE hands ready {view.RigPath} frames={clip.Poses.Length}" );
		}

		void Place( M[] pose )
		{
			M delta = inverse * pose[clip.Anchor];
			var turn = Rotation.LookAt( View( V.TransformNormal( V.UnitZ, delta ) ), View( V.TransformNormal( V.UnitY, delta ) ) );
			body.LocalPosition = wrist + View( pose[clip.Anchor].Translation - origin ) * 39.370079f + turn * grip;
			body.LocalRotation = turn * Rotation.FromYaw( 180 );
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
			Place( pose );
		}
	}
}
