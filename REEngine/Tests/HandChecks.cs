using System;
using System.IO;
using System.Text;
using REEngine;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;
using static REEngine.ReMesh.HandSkin;

static class HandChecks
{
	static void Check( bool valid )
	{
		if ( !valid ) throw new InvalidDataException( "Hand clip regression" );
	}

	internal static void Run()
	{
		Check( ReHeldModel.PoseFor( WeaponLoader.Style.Burst ) == "weapons/shotgun/shotgun_vm.prefab" );
		Check( ReHeldModel.PoseFor( WeaponLoader.Style.Rapid ) != ReHeldModel.PoseFor( WeaponLoader.Style.Standard ) );

		// Distinct props can share a pose without sharing an authored origin.
		var game = new RE7Mount();
		var first = game.HandProfile( "wp1010_Handgun" ).Value;
		var second = game.HandProfile( "wp1210_Handgun" ).Value;
		Check( first.Clip == second.Clip && first.Pivot != second.Pivot );
		Check( game.HandProfile( "unknown" ) == null );
		Check( first.Pivot.z == 1.7f );
		var chris = game.HandProfile( "wp1330_ChrisShotgun" ).Value;
		var machine = game.HandProfile( "wp1160_MachineGun" ).Value;
		Check( chris.Clip == "ShotgunA" && machine.Clip == "MachineGun" );
		Check( chris.Pivot.z < 0 && machine.Pivot.z < 0 );
		var fallback = new Vector3( 1, 0, 0 );
		Check( HandRig.Offset( "missing", Vector3.Zero, fallback ) == fallback );
		var center = new Vector3( 2, -3, 4 );
		var offset = HandRig.GripOffset( center, first.Pivot );
		Check( (offset + new Vector3( 2, -3, -4 ) - first.Pivot).Length < 0.0001f );

		// A reversed wrist must not flip the offset when the camera turns.
		var root = new Transform( new Vector3( 100, 20, 30 ), Rotation.FromYaw( 90 ) );
		var palm = new Vector3( 12, -4, -6 );
		foreach ( var yaw in new[] { 0f, 90f, 180f } )
		{
			var bone = root.ToWorld( new Transform( palm, Rotation.FromYaw( yaw ) ) );
			Check( (ReHeldModel.ViewPosition( root, bone, offset ) - palm - offset).Length < 0.001f );
		}

		// Match the same three landmarks across source and animated view space.
		var a = palm + new Vector3( 1, 1, 0 );
		var b = palm + new Vector3( -1, 1, 1 );
		var c = palm + new Vector3( 0, -2, -1 );
		Vector3 World( Vector3 point ) => root.ToWorld( new Transform( point, Rotation.Identity ) ).Position;
		var target = new Transform( HandRig.Palm( World( a ), World( b ), World( c ) ), Rotation.Identity );
		Check( (ReHeldModel.ViewPosition( root, target, offset ) - palm - offset).Length < 0.001f );

		// Binding cancels the original wrist axes but preserves subsequent motion.
		var wrist = new Transform( palm, Rotation.FromYaw( 180 ) );
		var facing = Rotation.FromYaw( 180 );
		var relative = ReHeldModel.BindToHand( wrist, palm + offset, facing );
		var rest = wrist.ToWorld( relative );
		Check( (rest.Position - palm - offset).Length < 0.001f );
		Check( (rest.Rotation.Forward - facing.Forward).Length < 0.001f );
		var turn = Rotation.FromPitch( -15 );
		var moved = new Transform( palm + Vector3.Up, turn * wrist.Rotation ).ToWorld( relative );
		Check( (moved.Position - palm - Vector3.Up - turn * offset).Length < 0.001f );
		Check( (moved.Rotation.Forward - turn * facing.Forward).Length < 0.001f );

		// A wrist twist during recoil must not bank the first-person model.
		var kick = Rotation.FromYaw( 9 ) * Rotation.FromPitch( -18 );
		foreach ( var roll in new[] { -55f, 0f, 42f } )
		{
			var current = kick * Rotation.FromRoll( roll ) * wrist.Rotation;
			var corrected = ReHeldModel.Upright( current * wrist.Rotation.Inverse );
			Check( (corrected.Forward - kick.Forward).Length < 0.001f );
			Check( (corrected.Up - kick.Up).Length < 0.001f );
		}

		// Synthetic two-frame rig. Bone 1 inherits the animated root transform.
		var data = new byte[12288];
		void Put( int at, int value ) => BitConverter.GetBytes( value ).CopyTo( data, at );
		void Float( int at, float value ) => Put( at, BitConverter.SingleToInt32Bits( value ) );
		void Name( int at, string value ) => Encoding.Unicode.GetBytes( value ).CopyTo( data, at );
		const int clip = 112, bones = 256;
		Put( 0, 524 ); Put( 4, 0x74736c6d ); Put( 16, 96 ); Put( 32, 52 );
		Put( 48, 1 ); Name( 52, "pl0000_Test" ); Put( 96, clip );
		Put( clip, 492 ); Put( clip + 4, 0x20746f6d ); Put( clip + 16, 128 );
		Put( clip + 24, 8000 ); Put( clip + 88, 160 ); Name( clip + 160, "pl0000_Test_AimShoot" );
		Float( clip + 96, 1 ); Put( clip + 112, 61 | 61 << 16 ); Put( clip + 120, 60 );
		Put( clip + 128, bones );
		for ( int i = 0; i < 61; ++i )
		{
			int row = clip + bones + i * 80, name = 5200 + 32 * i;
			Put( row, name );
			Name( clip + name, i switch { 0 => "R_Hand", 1 => "R_Wep", 2 => "L_Hand", 3 => "R_IndexF2", 4 => "R_MiddleF1", 5 => "R_Thumb2", _ => $"joint{i}" } );
			if ( i != 0 ) Put( row + 8, bones );
			Float( row + 32, 1 );
			int track = clip + 8000 + i * 12;
			Put( track, i | 2 << 16 ); Put( track + 8, i == 0 ? 9000 : 9040 );
		}
		Put( clip + 9000, 0x2c0112 ); Put( clip + 9004, 2 ); Put( clip + 9008, 9100 );
		Put( clip + 9012, 9200 ); data[clip + 9101] = 1; Float( clip + 9220, 0.7071068f );
		Put( clip + 9040, 0x243112 ); Put( clip + 9044, 1 ); Put( clip + 9052, 9300 );
		var result = HandClip.Read( data, out string key );
		Check( result != null && key == "Test" && result.Poses.Length == 2 );
		Check( result.Poses[0][result.Anchor].Translation.X == 2 );
		Check( Math.Abs( result.Poses[1][result.Anchor].Translation.Y - 1 ) < 0.001f );
		// A point attached away from the wrist follows its rotation around the shared origin.
		var origin = new V( 0.12f, 1.5f, 0.42f );
		var start = result.Poses[0][result.Anchor];
		Check( M.Invert( start, out var inverse ) );
		foreach ( var pose in result.Poses )
		{
			var anchor = pose[result.Anchor];
			var motion = RelativeMotion( inverse, anchor, origin );
			var point = new V( 0.03f, 0.06f, 0.11f );
			var local = View( V.Transform( point, start ) - origin );
			var expected = View( V.Transform( point, anchor ) - origin );
			Check( (HandRig.Turn( motion ) * local + View( motion.Translation ) - expected).Length < 0.0001f );
		}
		HandRig.Register( "fixture", result, first.Pivot );
		Check( HandRig.Offset( "fixture", center, fallback ) == fallback );
		HandRig.Forget( "fixture" );
		for ( int i = 0; i < 9300; i += 59 )
			Check( HandClip.Read( data[..i], out _ ) == null );
		Put( clip + 112, 61 | 65 << 16 );
		Check( HandClip.Read( data, out _ ) == null );
		for ( int i = 61; i < 65; i++ )
			Put( clip + 8000 + 12 * i + 4, unchecked( (int)(i % 2 == 1 ? 0x98586f63u : 0xabb4fb8eu) ) );
		Check( HandClip.Read( data, out _ ) != null );
		Put( clip + 9012, int.MaxValue );
		Check( HandClip.Read( data, out _ ) == null );
	}
}
