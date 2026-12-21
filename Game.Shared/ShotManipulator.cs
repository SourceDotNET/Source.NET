#if CLIENT_DLL || GAME_DLL
using Source.Common.Mathematics;

using System.Numerics;

namespace Game.Shared;

public struct ShotManipulator
{
	Vector3 ShotDirection;
	Vector3 Right;
	Vector3 Up;
	Vector3 Result;

	public ShotManipulator(in Vector3 forward) {
		SetShootDir(forward);
	}

	public void SetShootDir(in Vector3 forward) {
		ShotDirection = forward;
		MathLib.VectorVectors(ShotDirection, out Right, out Up);
	}

	public readonly Vector3 GetShotDirection() => ShotDirection;
	public readonly Vector3 GetResult() => Result;
	public readonly Vector3 GetRightVector() => Right;
	public readonly Vector3 GetUpVector() => Up;

	public Vector3 ApplySpread(in Vector3 spread, float bias = 1.0f) {
		float x, y, z;

		if (bias > 1.0f)
			bias = 1.0f;
		else if (bias < 0.0f)
			bias = 0.0f;

		float shotBiasMin = ai_shot_bias_min.GetFloat();
		float shotBiasMax = ai_shot_bias_max.GetFloat();

		float shotBias = ((shotBiasMax - shotBiasMin) * bias) + shotBiasMin;

		float flatness = MathF.Abs(shotBias) * 0.5f;

		do {
			x = random.RandomFloat(-1, 1) * flatness + random.RandomFloat(-1, 1) * (1 - flatness);
			y = random.RandomFloat(-1, 1) * flatness + random.RandomFloat(-1, 1) * (1 - flatness);
			if (shotBias < 0) {
				x = (x >= 0) ? 1.0f - x : -1.0f - x;
				y = (y >= 0) ? 1.0f - y : -1.0f - y;
			}
			z = x * x + y * y;
		} while (z > 1);

		Result = ShotDirection + x * spread.X * Right + y * spread.Y * Up;

		return Result;
	}
}
#endif
