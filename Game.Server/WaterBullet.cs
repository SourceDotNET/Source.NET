using Source.Common;
using Source;
using Game.Shared;
using Source.Common.Formats.BSP;
using Source.Common.Mathematics;
using System.Numerics;
namespace Game.Server;
[LinkEntityToClass("waterbullet")]
[NetworkName("CWaterBullet")]
public partial class WaterBullet : BaseAnimating
{
	[NetworkTable]
	public static readonly new NetworkProp[] Props = [
	];

	public const float WATER_BULLET_BUBBLES_PER_INCH = 0.05f;

	public override void Precache() {
		PrecacheModel("models/weapons/w_bullet.mdl");
	}

	public void Spawn(in Vector3 origin, in Vector3 dir) {
		Precache();

		SetSolid(SolidType.BBox);
		SetModel("models/weapons/w_bullet.mdl");
		Util.SetSize(this, vec3_origin, vec3_origin);

		SetMoveType(Source.MoveType.Fly);

		SetGravity(0.0f);

		SetAbsOrigin(origin);

		SetAbsVelocity(dir * 1500.0f);
		MathLib.VectorAngles(GetAbsVelocity(), out QAngle angles);
		SetAbsAngles(angles);

		SetCollisionGroup(Source.CollisionGroup.Debris);
		SetTouch(Touch);

		SetThink(BulletThink);
		SetNextThink(gpGlobals.CurTime);
	}

	public void BulletThink() {
		SetNextThink(gpGlobals.CurTime + 0.05f);

		MathLib.AngleVectors(GetAbsAngles(), out Vector3 forward);
		SetAbsVelocity(forward * 1500.0f);
	}

	public override void Touch(BaseEntity? other) {
		Vector3 dir = GetAbsVelocity();
		float speed = MathLib.VectorNormalize(ref dir);

		Vector3 start = GetAbsOrigin() - (dir * 8);
		Vector3 end = GetAbsOrigin() + (dir * speed);

		Util.TraceLine(start, end, Mask.Shot, null, Source.CollisionGroup.None, out Trace tr);
		Util.ImpactTrace(ref tr, DamageType.Bullet);

		Util.Remove(this);
	}
}
