using Game.Shared;

using Source.Common.Formats.BSP;
using Source.Common.Mathematics;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Text;

namespace Game.Client;

public partial class C_BaseEntity
{
	public void PhysicsPushEntity(in Vector3 push, ref Trace trace) {
		MathLib.VectorCopy(GetAbsOrigin(), out Vector3 prevOrigin);

		PhysicsCheckSweep(prevOrigin, push, ref trace);

		if (trace.Fraction != 0)
			SetAbsOrigin(trace.EndPos);

		// CLIENT DLL HACKS
		NetworkOrigin = GetLocalOrigin();
		NetworkAngles = GetLocalAngles();

		//	InvalidatePhysicsRecursive( POSITION_CHANGED | ANGLES_CHANGED );

		if (trace.Ent != null) {
			PhysicsImpact(trace.Ent, ref trace);
		}
	}

	public void PhysicsCheckSweep(in Vector3 absStart, in Vector3 absDelta, ref Trace trace) {
		Mask mask = PhysicsSolidMaskForEntity();

		MathLib.VectorAdd(absStart, absDelta, out Vector3 absEnd);

		// Set collision type
		if (!IsSolid() || IsSolidFlagSet(Source.SolidFlags.VolumeContents)) {
			// don't collide with monsters
			mask &= ~(Mask)Contents.Monster;
		}

		Physics_TraceHull(this, absStart, absEnd, WorldAlignMins(), WorldAlignMaxs(), mask, ref trace);
	}

	static void Physics_TraceHull(C_BaseEntity baseEntity, in Vector3 start, in Vector3 end, in Vector3 hullMin, in Vector3 hullMax, Mask mask, ref Trace ptr) {
		Util.TraceHull(start, end, hullMin, hullMax, mask, baseEntity, baseEntity.GetCollisionGroup(), out ptr);
	}
}
