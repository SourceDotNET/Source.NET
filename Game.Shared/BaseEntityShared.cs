#if CLIENT_DLL || GAME_DLL
global using static Game.
#if CLIENT_DLL
Client
#else
Server
#endif
	.BaseEntityConstants;



#if CLIENT_DLL
global using BaseEntity = Game.Client.C_BaseEntity;

using Source.Common;

namespace Game.Client;
#else
global using BaseEntity = Game.Server.BaseEntity;

using Source.Common;

namespace Game.Server;
#endif

using CommunityToolkit.HighPerformance;

using Source;

using System.Numerics;

using Source.Common.Mathematics;

using Game.Shared;


using Table =
#if CLIENT_DLL
	RecvTable;
#else
	SendTable;
#endif

using Class =
#if CLIENT_DLL
	ClientClass;
#else
	ServerClass;
#endif

using FIELD = Source.FIELD<BaseEntity>;

using System.Runtime.CompilerServices;

using Source.Common.Commands;
using Source.Common.Engine;
using Source.Common.Formats.BSP;
using Source.Common.Physics;

using System.Text;

public static class BaseEntityConstants
{
#if HL2_EPISODIC
	public static readonly ConVar hl2_episodic = new("hl2_episodic", "1", FCvar.Replicated);
#else
	public static readonly ConVar hl2_episodic = new("hl2_episodic", "0", FCvar.Replicated);
#endif
	public static readonly ConVar ai_shot_bias_min = new("ai_shot_bias_min", "-1.0", FCvar.Replicated);
	public static readonly ConVar ai_shot_bias_max = new("ai_shot_bias_max", "1.0", FCvar.Replicated);
	public static readonly ConVar ai_debug_shoot_positions = new("ai_debug_shoot_positions", "0", FCvar.Replicated | FCvar.Cheat);

	public const int NUM_PARENTATTACHMENT_BITS = 8; // < gmod increased 6 . 8
	public const int VPHYSICS_MAX_OBJECT_LIST_COUNT = 1024;

	public static void SpawnBlood(Vector3 spot, in Vector3 dir, BloodColor bloodColor, float damage) {
		Util.BloodDrips(spot, dir, bloodColor, (int)damage);
	}
}

public struct BulletsTraceFilter(CollisionGroup collisionGroup) : ITraceFilter
{
	public TraceFilterSimpleList SimpleList = new(collisionGroup);

	public void SetPassEntity(IHandleEntity? passEntity) => SimpleList.Simple.PassEntity = passEntity;
	public void AddEntityToIgnore(IHandleEntity? entity) => SimpleList.AddEntityToIgnore(entity);

	public bool ShouldHitEntity(IHandleEntity handleEntity, Contents contentsMask) {
#if GAME_DLL
		if (SimpleList.PassEntities.Count != 0) {
			BaseEntity? entity = EntityFromEntityHandle(handleEntity);
			BaseEntity? passEntity = EntityFromEntityHandle(SimpleList.PassEntities[0]);
			if (entity != null && passEntity != null && entity.GetOwnerEntity() == passEntity &&
				passEntity.IsSolidFlagSet(SolidFlags.NotSolid) && passEntity.IsSolidFlagSet(SolidFlags.CustomBoxTest) &&
				passEntity.IsSolidFlagSet(SolidFlags.CustomRayTest))
				return false;
		}
#endif
		return SimpleList.ShouldHitEntity(handleEntity, contentsMask);
	}
}

[Flags]
public enum EntityCapabilities : uint
{
	MustSpawn = 0x00000001,
	AcrossTransition = 0x00000002,
	ForceTransition = 0x00000004,
	NotifyOnTransition = 0x00000008,
	ImpulseUse = 0x00000010,
	ContinuousUse = 0x00000020,
	OnOffUse = 0x00000040,
	DirectionalUse = 0x00000080,
	UseOnGround = 0x00000100,
	UseInRadius = 0x00000200,
	SaveNonNetworkable = 0x00000400,
	Master = 0x10000000,
	WorldcraftEditPosition = 0x40000000, // guessing this is referring to worldcraft/hammer with WC
	DontSave = 0x80000000
}

public enum InvalidatePhysicsBits
{
	PositionChanged = 0x1,
	AnglesChanged = 0x2,
	VelocityChanged = 0x4,
	AnimationChanged = 0x8,
}

public partial class
#if CLIENT_DLL
	C_BaseEntity
#else
	BaseEntity
#endif
{
	public const int BASEENTITY_MSG_REMOVE_DECALS = 1;


	public bool IsAnimatedEveryTick() => AnimatedEveryTick;
	public bool IsSimulatedEveryTick() => SimulatedEveryTick;

	static int FireBullets__tracerCount;
	public virtual void FireBullets(in FireBulletsInfo info) {
		Trace tr = default;
		AmmoDef ammoDef = GetAmmoDef();
		DamageType damageType = ammoDef.DamageType(info.AmmoType);
		AmmoFlags ammoFlags = ammoDef.Flags(info.AmmoType);

#if HL2MP && GAME_DLL
		bool doServerEffects = false;
#else
		bool doServerEffects = true;
#endif

		int playerDamage = info.PlayerDamage;
		if (playerDamage == 0) {
			if ((ammoFlags & AmmoFlags.InterpretPlrDamageAsDamageToPlayer) != 0)
				playerDamage = ammoDef.PlrDamage(info.AmmoType);
		}

		BaseEntity attacker = info.Attacker ?? this;

		if (g_MultiDamage.GetTarget() != null)
			ApplyMultiDamage();

		ClearMultiDamage();
		g_MultiDamage.TakeDamageInfo.SetDamageType(damageType | DamageType.NeverGib);

		Vector3 vecDir;
		Vector3 vecEnd;

		BulletsTraceFilter traceFilter = new(Source.CollisionGroup.None);
		traceFilter.SetPassEntity(this);
		traceFilter.AddEntityToIgnore(info.AdditionalIgnoreEnt);

#if HL2_EPISODIC && GAME_DLL
		if (MyCombatCharacterPointer() != null && MyCombatCharacterPointer()!.IsInAVehicle())
			traceFilter.AddEntityToIgnore(MyCombatCharacterPointer()!.GetVehicleEntity());
#endif

		bool underwaterBullets = ShouldDrawUnderwaterBulletBubbles();
		bool startedInWater = false;
		if (underwaterBullets)
			startedInWater = (enginetrace.GetPointContents(info.Src, out _) & (Contents.Water | Contents.Slime)) != 0;

		int seed = 0;
		if (IsPlayer())
			seed = GetPredictionRandomSeed() & 255;

#if HL2MP && GAME_DLL
		int effectSeed = seed;
#endif

		ShotManipulator manipulator = new(info.DirShooting);

		bool doImpacts = false;
		bool doTracers = false;

		float cumulativeDamage = 0.0f;

		for (int shot = 0; shot < info.Shots; shot++) {
			bool hitWater = false;
			bool hitGlass = false;

			if (IsPlayer())
				RandomSeed(seed);

			if (shot == 0 && info.Shots > 1 && (info.Flags & FireBulletsFlags.FirstShotAccurate) != 0)
				vecDir = manipulator.GetShotDirection();
			else
				vecDir = manipulator.ApplySpread(info.Spread);

			vecEnd = info.Src + vecDir * info.Distance;

			if (IsPlayer() && info.Shots > 1 && (shot % 2) != 0)
				Util.TraceHull(info.Src, vecEnd, new Vector3(-3, -3, -3), new Vector3(3, 3, 3), Mask.Shot, ref traceFilter, out tr);
			else
				Util.TraceLine(info.Src, vecEnd, Mask.Shot, ref traceFilter, out tr);

			if (tr.StartSolid) {
				tr.EndPos = tr.StartPos;
				tr.Fraction = 0.0f;
			}

#if GAME_DLL
			if (ai_debug_shoot_positions.GetBool())
				DebugOverlay.Line(info.Src, vecEnd, 255, 255, 255, false, .1f);
#endif

			if (startedInWater) {
#if GAME_DLL
				CreateBubbleTrailTracer(info.Src, tr.EndPos, vecDir);
#endif
				hitWater = true;
			}

			TakeDamageInfo triggerInfo = new(attacker, attacker, info.Damage, damageType);
			CalculateBulletDamageForce(ref triggerInfo, info.AmmoType, vecDir, tr.EndPos, 1.0f);
			triggerInfo.ScaleDamageForce(info.DamageForceScale);
			triggerInfo.SetAmmoType(info.AmmoType);
#if GAME_DLL
			TraceAttackToTriggers(triggerInfo, tr.StartPos, tr.EndPos, vecDir);
#endif

			if (info.AmmoType == -1) {
				DevMsg("ERROR: Undefined ammo type!\n");
				return;
			}

			Vector3 tracerDest = tr.EndPos;

			if (tr.Fraction != 1.0f) {
#if GAME_DLL
				UpdateShotStatistics(ref tr);

				SoundEntChannel soundEntChannel = (info.Flags & FireBulletsFlags.TemporaryDangerSound) != 0 ? SoundEntChannel.BulletImpact : SoundEntChannel.Unspecified;

				SoundEnt.InsertSound(SoundInstanceType.BulletImpact, tr.EndPos, 200, 0.5f, this, soundEntChannel);
#endif

				if (!hitWater && (enginetrace.GetPointContents(tr.EndPos, out _) & (Contents.Water | Contents.Slime)) != 0)
					hitWater = HandleShotImpactingWater(info, vecEnd, ref traceFilter, ref tracerDest);

				float actualDamage = info.Damage;

				if (playerDamage != 0) {
					if (tr.Ent!.IsPlayer())
						actualDamage = playerDamage;
#if GAME_DLL
					else if (tr.Ent!.GetServerVehicle() != null) {
						if (tr.Ent!.GetServerVehicle()!.GetPassenger() != null && tr.Ent!.GetServerVehicle()!.GetPassenger()!.IsPlayer())
							actualDamage = playerDamage;
					}
#endif
				}

				DamageType actualDamageType = damageType;
				if (actualDamage == 0.0f)
					actualDamage = g_pGameRules.GetAmmoDamage(attacker, tr.Ent, info.AmmoType);
				else
					actualDamageType = damageType | ((actualDamage > 16) ? DamageType.AlwaysGib : DamageType.NeverGib);

				if (!hitWater || (info.Flags & FireBulletsFlags.DontHitUnderwater) == 0) {
					TakeDamageInfo dmgInfo = new(this, attacker, actualDamage, actualDamageType);
					ModifyFireBulletsDamage(ref dmgInfo);
					CalculateBulletDamageForce(ref dmgInfo, info.AmmoType, vecDir, tr.EndPos, 1.0f);
					dmgInfo.ScaleDamageForce(info.DamageForceScale);
					dmgInfo.SetAmmoType(info.AmmoType);
					tr.Ent!.DispatchTraceAttack(dmgInfo, vecDir, ref tr);

					if (ToBaseCombatCharacter(tr.Ent) != null)
						cumulativeDamage += dmgInfo.GetDamage();

					if (startedInWater || !hitWater || (info.Flags & FireBulletsFlags.AllowWaterSurfaceImpacts) != 0) {
						if (doServerEffects)
							DoImpactEffect(ref tr, damageType);
						else
							doImpacts = true;
					}
					else {
						EffectData data = new();
						data.Start = tr.StartPos;
						data.Origin = tr.EndPos;
						data.DamageType = (int)damageType;

						DispatchEffect("RagdollImpact", data);
					}

#if GAME_DLL
					if ((ammoFlags & AmmoFlags.ForceDropIfCarried) != 0)
						Pickup.ForcePlayerToDropThisObject(tr.Ent);
#endif
				}
			}

			if (tr.Ent != null) {
#if GAME_DLL
				SurfaceData_ptr? psurf = physprops.GetSurfaceData(tr.Surface.SurfaceProps);
				if (psurf != null && (CharTex)psurf.Game.Material == CharTex.Glass && tr.Ent.ClassMatches("func_breakable")) {
					if (!tr.Ent.HasSpawnFlags(Breakable.SF_BREAK_NO_BULLET_PENETRATION))
						hitGlass = true;
				}
#endif
			}

			if (info.TracerFreq != 0 && (FireBullets__tracerCount++ % info.TracerFreq) == 0 && !hitGlass) {
				if (doServerEffects) {
					ComputeTracerStartPosition(info.Src, out Vector3 tracerSrc);

					Trace tracer = tr;
					tracer.EndPos = tracerDest;

					MakeTracer(tracerSrc, tracer, ammoDef.TracerType(info.AmmoType));
				}
				else
					doTracers = true;
			}

#if GAME_DLL
			if (hitGlass)
				HandleShotImpactingGlass(info, ref tr, vecDir, ref traceFilter);
#endif

			seed++;
		}

#if HL2MP && GAME_DLL
		if (!doServerEffects)
			TE_HL2MPFireBullets(EntIndex(), tr.StartPos, info.DirShooting, info.AmmoType, effectSeed, info.Shots, info.Spread.X, info.Spread.Y, doTracers, doImpacts);
#endif

#if GAME_DLL
		ApplyMultiDamage();
#endif
	}

	public bool ShouldDrawUnderwaterBulletBubbles() {
#if HL2_DLL && GAME_DLL
		BaseEntity? player = (gpGlobals.MaxClients == 1) ? Util.GetLocalPlayer() : null;
		return player != null && player.GetWaterLevel() == Shared.WaterLevel.Eyes;
#else
		return false;
#endif
	}

	public bool IsStandable() {
		if ((GetSolidFlags() & SolidFlags.NotStandable) != 0)
			return false;

		if (GetSolid() == SolidType.BSP || GetSolid() == SolidType.VPhysics || GetSolid() == SolidType.BBox)
			return true;

		return IsBSPModel();
	}

	public bool IsBSPModel() {
		if (GetSolid() == SolidType.BSP)
			return true;

		Model? model = modelinfo.GetModel(GetModelIndex());
		if (GetSolid() == SolidType.VPhysics && modelinfo.GetModelType(model) == ModelType.Brush)
			return true;

		return false;
	}

	public virtual bool ShouldDrawWaterImpacts() => true;
	public virtual void ModifyFireBulletsDamage(ref TakeDamageInfo dmgInfo) { }

	public bool HandleShotImpactingWater<IF>(in FireBulletsInfo info, in Vector3 vecEnd, ref IF traceFilter, ref Vector3 tracerDest) where IF : struct, ITraceFilter {
		Util.TraceLine(info.Src, vecEnd, Mask.Shot | (Mask)(Contents.Water | Contents.Slime), ref traceFilter, out Trace waterTrace);

		if ((enginetrace.GetPointContents(waterTrace.EndPos - new Vector3(0, 0, 0.1f), out _) & (Contents.Water | Contents.Slime)) == 0)
			return false;

		if (ShouldDrawWaterImpacts()) {
			int minSplashSize = GetAmmoDef().MinSplashSize(info.AmmoType);
			int maxSplashSize = GetAmmoDef().MaxSplashSize(info.AmmoType);

			EffectData data = new();
			data.Origin = waterTrace.EndPos;
			data.Normal = waterTrace.Plane.Normal;
			data.Scale = random.RandomFloat(minSplashSize * 1.0f, maxSplashSize * 1.0f);
			if ((waterTrace.Contents & Contents.Slime) != 0)
				data.Flags |= (int)WaterSplashFlags.InSlime;

			DispatchEffect("gunshotsplash", data);
		}

#if GAME_DLL
		if (ShouldDrawUnderwaterBulletBubbles()) {
			WaterBullet? waterBullet = (WaterBullet?)CreateEntityByName("waterbullet");
			if (waterBullet != null) {
				waterBullet.Spawn(waterTrace.EndPos, info.DirShooting);

				EffectData tracerData = new();
				tracerData.Start = waterTrace.EndPos;
				tracerData.Origin = waterTrace.EndPos + info.DirShooting * 400.0f;
				tracerData.Flags = (int)TracerType.WaterBullet;
				DispatchEffect("TracerSound", tracerData);
			}
		}
#endif

		tracerDest = waterTrace.EndPos;
		return true;
	}

	public virtual void TraceAttack(in TakeDamageInfo info, in Vector3 dir, ref Trace ptr, ref DmgAccumulator accumulator) {
		Vector3 origin = ptr.EndPos - dir * 4;

		if (m_takedamage != 0) {
#if GAME_DLL
			if (!Unsafe.IsNullRef(ref accumulator))
				accumulator.AccumulateMultiDamage(info, this);
			else
#endif
				AddMultiDamage(info, this);

			BloodColor blood = BloodColor();

			if (blood != Shared.BloodColor.DontBleed) {
				SpawnBlood(origin, dir, blood, info.GetDamage());
				TraceBleed(info.GetDamage(), dir, ref ptr, info.GetDamageType());
			}
		}
	}

	public virtual void DoImpactEffect(ref Trace tr, DamageType damageType) {
		Util.ImpactTrace(ref tr, damageType);
	}

	public void ComputeTracerStartPosition(in Vector3 shotSrc, out Vector3 tracerStart) {
#if !HL2MP
		if (g_pGameRules.IsMultiplayer()) {
			tracerStart = new Vector3(999, 999, 999);
			return;
		}
#endif

		if (IsPlayer()) {
			BasePlayer player = ToBasePlayer(this)!;
			player.EyeVectors(out Vector3 forward, out Vector3 right);
			tracerStart = shotSrc + new Vector3(0, 0, -4) + right * 2 + forward * 16;
		}
		else {
			tracerStart = shotSrc;

			BaseCombatCharacter? bcc = MyCombatCharacterPointer();
			if (bcc != null) {
				BaseCombatWeapon? weapon = bcc.GetActiveWeapon();

				if (weapon != null) {
					if (weapon.GetAttachment(1, out Vector3 muzzle, out QAngle _))
						tracerStart = muzzle;
				}
			}
		}
	}

	public virtual void MakeTracer(in Vector3 tracerSrc, in Trace tr, AmmoTracer tracerType) {
		ReadOnlySpan<char> tracerName = GetTracerType();

		Vector3 newSrc = tracerSrc;

		int attachment = GetTracerAttachment();

		switch (tracerType) {
			case AmmoTracer.Line:
				Util.Tracer(newSrc, tr.EndPos, EntIndex(), attachment, 0.0f, false, tracerName);
				break;

			case AmmoTracer.LineAndWhiz:
				Util.Tracer(newSrc, tr.EndPos, EntIndex(), attachment, 0.0f, true, tracerName);
				break;
		}
	}

	public virtual int GetTracerAttachment() {
		int attachment = TRACER_DONT_USE_ATTACHMENT;

		if (g_pGameRules.IsMultiplayer())
			attachment = 1;

		return attachment;
	}

	public virtual BloodColor BloodColor() => Shared.BloodColor.DontBleed;

	public void TraceBleed(float damage, in Vector3 dir, ref Trace ptr, DamageType bitsDamageType) {
		if (BloodColor() == Shared.BloodColor.DontBleed || BloodColor() == Shared.BloodColor.Mech)
			return;

		if (damage == 0)
			return;

		if ((bitsDamageType & (DamageType.Crush | DamageType.Bullet | DamageType.Slash | DamageType.Blast | DamageType.Club | DamageType.Airboat)) == 0)
			return;

		float noise;
		int count;

#if GAME_DLL
		if (!IsAlive()) {
			if (GetMaxHealth() <= 0)
				return;
			else
				MaxHealth -= 1;
		}
#endif

		if (damage < 10) {
			noise = 0.1f;
			count = 1;
		}
		else if (damage < 25) {
			noise = 0.2f;
			count = 2;
		}
		else {
			noise = 0.3f;
			count = 4;
		}

		float traceDist = (bitsDamageType & DamageType.Airboat) != 0 ? 384.0f : 172.0f;
		for (int i = 0; i < count; i++) {
			Vector3 traceDir = dir * -1;

			traceDir.X += random.RandomFloat(-noise, noise);
			traceDir.Y += random.RandomFloat(-noise, noise);
			traceDir.Z += random.RandomFloat(-noise, noise);

			Util.TraceLine(ptr.EndPos, ptr.EndPos + traceDir * -traceDist, Mask.SolidBrushOnly & ~(Mask)Contents.Grate, this, Source.CollisionGroup.None, out Trace bloodtr);

			if (bloodtr.Fraction != 1.0f)
				Util.BloodDecalTrace(ref bloodtr, BloodColor());
		}
	}

	public virtual ReadOnlySpan<char> GetTracerType() => default;

	public virtual void DecalTrace(ref Trace trace, ReadOnlySpan<char> decalName) {
	}

	public virtual void ImpactTrace(ref Trace trace, DamageType damageType, ReadOnlySpan<char> customImpactName = default) {
		Assert(trace.Ent != null);

		BaseEntity entity = trace.Ent!;

		EffectData data = new();
		data.Origin = trace.EndPos;
		data.Start = trace.StartPos;
		data.SurfaceProp = (short)trace.Surface.SurfaceProps;
		data.DamageType = (int)damageType;
		data.HitBox = trace.HitBox;
#if CLIENT_DLL
		data.Entity = cl_entitylist.EntIndexToHandle(entity.EntIndex());
#else
		data.EntIndex = entity.EntIndex();
#endif

		if (customImpactName.IsEmpty)
			DispatchEffect("Impact", data);
		else
			DispatchEffect(customImpactName, data);
	}
	public virtual Vector3 EyePosition() => GetAbsOrigin() + GetViewOffset();
	public virtual ref readonly QAngle EyeAngles() => ref GetAbsAngles();
	public void InvalidatePhysicsRecursive(InvalidatePhysicsBits changeFlags) {
		EFL dirtyFlags = 0;

		if ((changeFlags & InvalidatePhysicsBits.VelocityChanged) != 0)
			dirtyFlags |= EFL.DirtyAbsVelocity;

		if ((changeFlags & InvalidatePhysicsBits.PositionChanged) != 0) {
			dirtyFlags |= EFL.DirtyAbsTransform;

#if !CLIENT_DLL
			NetworkProp().MarkPVSInformationDirty();
#endif

			CollisionProp().MarkPartitionHandleDirty();
		}

		// NOTE: This has to be done after velocity + position because we change the
		// changeFlags for child entities. An angle change also requires recomputing position.
		if ((changeFlags & InvalidatePhysicsBits.AnglesChanged) != 0) {
			dirtyFlags |= EFL.DirtyAbsTransform;
			if (CollisionProp().DoesRotationInvalidateSurroundingBox())
				// NOTE: This will handle the KD-tree, surrounding bounds, PVS
				// render-to-texture shadow, shadow projection, and client leaf dirty
				CollisionProp().MarkSurroundingBoundsDirty();
			else {
#if CLIENT_DLL
				MarkRenderHandleDirty();
				g_ClientShadowMgr.AddToDirtyShadowList(this);
				g_ClientShadowMgr.MarkRenderToTextureShadowDirty(GetShadowHandle());
#endif
			}
			changeFlags |= InvalidatePhysicsBits.PositionChanged | InvalidatePhysicsBits.VelocityChanged;
		}

		AddEFlags(dirtyFlags);

		bool onlyDueToAttachment = false;
		if ((changeFlags & InvalidatePhysicsBits.AnimationChanged) != 0) {
#if CLIENT_DLL
			g_ClientShadowMgr.MarkRenderToTextureShadowDirty(GetShadowHandle());
#endif

			if ((changeFlags & (InvalidatePhysicsBits.PositionChanged | InvalidatePhysicsBits.VelocityChanged | InvalidatePhysicsBits.AnglesChanged)) == 0)
				onlyDueToAttachment = true;

			changeFlags = InvalidatePhysicsBits.PositionChanged | InvalidatePhysicsBits.AnglesChanged | InvalidatePhysicsBits.VelocityChanged;
		}

		for (BaseEntity? child = FirstMoveChild(); child != null; child = child.NextMovePeer()) {
			if (onlyDueToAttachment) {
#if CLIENT_DLL
				if ((child.ParentAttachment == 0) && !child.IsFollowingEntity())
					continue;
#else
				if (child.ParentAttachment == 0)
					continue;
#endif
			}
			child.InvalidatePhysicsRecursive(changeFlags);
		}
	}


	public static bool IsSimulatingOnAlternateTicks() => false; // TODO

	public bool IsAlive() => LifeState == (int)Source.LifeState.Alive;

	[NetworkVar("m_bIsPlayerSimulated")]
	protected partial bool b_IsPlayerSimulated { get; set; }
	public bool IsPlayerSimulated() => b_IsPlayerSimulated;

	public void AddFlag(EntityFlags flag) => flags |= (int)flag;
	public void RemoveFlag(EntityFlags flag) => flags &= (int)~flag;
	public void ClearFlags() => flags = 0;
	public void ToggleFlag(EntityFlags flag) => flags ^= (int)flag;

	public int GetFirstThinkTick() {
		int minTick = TICK_NEVER_THINK;

		if (NextThinkTick > 0)
			minTick = (int)NextThinkTick;

		for (int i = 0; i < ThinkFunctions.Count; i++) {
			int next = (int)ThinkFunctions[i].NextThinkTick;
			if (next > 0) {
				if (next < minTick || minTick == TICK_NEVER_THINK)
					minTick = next;
			}
		}

		return minTick;
	}

	public virtual void ModifyEmitSoundParams(ref EmitSound_t parms) {
#if CLIENT_DLL
		if (g_pGameRules != null)
			parms.SoundName = g_pGameRules.TranslateEffectForVisionFilter("sounds", parms.SoundName);
#endif
	}

	public void DispatchTraceAttack(in TakeDamageInfo info, in Vector3 dir, ref Trace ptr, ref DmgAccumulator accumulator) {
#if GAME_DLL
		if (!PassesDamageFilter(info))
			return;
#endif

		TraceAttack(info, dir, ref ptr, ref accumulator);
	}
	public void DispatchTraceAttack(in TakeDamageInfo info, in Vector3 dir, ref Trace ptr)
		=> DispatchTraceAttack(in info, in dir, ref ptr, ref Unsafe.NullRef<DmgAccumulator>());

	public long GetNextThinkTick(ReadOnlySpan<char> context = default) {
		// Are we currently in a think function with a context?
		int index = 0;
		if (context.IsEmpty) {
#if DEBUG
			if (CurrentThinkContext != NO_THINK_CONTEXT)
				Msg($"Warning: Getting base nextthink time within think context {ThinkFunctions[CurrentThinkContext].Context}\n");
#endif

			if (NextThinkTick == TICK_NEVER_THINK)
				return TICK_NEVER_THINK;

			// Old system
			return NextThinkTick;
		}
		else
			// Find the think function in our list
			index = GetIndexForThinkContext(context);

		if (index == NO_THINK_CONTEXT)
			return TICK_NEVER_THINK;

		ref ThinkFunc tf = ref ThinkFunctions.AsSpan()[index];

		if (tf.NextThinkTick == TICK_NEVER_THINK)
			return TICK_NEVER_THINK;

		return tf.NextThinkTick;
	}

	public void SetLastThink(int contextIndex, TimeUnit_t thinkTime) {
		int thinkTick = (thinkTime == TICK_NEVER_THINK) ? TICK_NEVER_THINK : TIME_TO_TICKS(thinkTime);

		if (contextIndex < 0)
			LastThinkTick = thinkTick;
		else
			ThinkFunctions.AsSpan()[contextIndex].LastThinkTick = thinkTick;
	}

	public TimeUnit_t GetNextThink(int contextIndex) {
		if (contextIndex < 0)
			return NextThinkTick * TICK_INTERVAL;

		return ThinkFunctions.AsSpan()[contextIndex].NextThinkTick * TICK_INTERVAL;
	}

	public long GetNextThinkTick(int contextIndex) {
		if (contextIndex < 0)
			return NextThinkTick;

		return ThinkFunctions.AsSpan()[contextIndex].NextThinkTick;
	}

	public TimeUnit_t GetLastThink(ReadOnlySpan<char> context) {
		// Are we currently in a think function with a context?
		int index = 0;
		if (context.IsEmpty) {
#if DEBUG
			if (CurrentThinkContext != NO_THINK_CONTEXT)
				Msg($"Warning: Getting base lastthink time within think context {ThinkFunctions[CurrentThinkContext].Context}\n");
#endif
			// Old system
			return LastThinkTick * TICK_INTERVAL;
		}
		else
			// Find the think function in our list
			index = GetIndexForThinkContext(context);

		return ThinkFunctions.AsSpan()[index].LastThinkTick * TICK_INTERVAL;
	}

	public long GetLastThinkTick(ReadOnlySpan<char> context) {
		// Are we currently in a think function with a context?
		int index = 0;
		if (context.IsEmpty) {
#if DEBUG
			if (CurrentThinkContext != NO_THINK_CONTEXT)
				Msg($"Warning: Getting base lastthink time within think context {ThinkFunctions[CurrentThinkContext].Context}\n");
#endif
			// Old system
			return LastThinkTick;
		}
		else
			// Find the think function in our list
			index = GetIndexForThinkContext(context);

		return ThinkFunctions.AsSpan()[index].LastThinkTick;
	}

	public bool WillThink() {
		if (NextThinkTick > 0)
			return true;

		for (int i = 0; i < ThinkFunctions.Count; i++)
			if (ThinkFunctions[i].NextThinkTick > 0)
				return true;

		return false;
	}

	public virtual bool ShouldCollide(CollisionGroup collisionGroup, Contents contentsMask) {
		if (CollisionGroup == (int)Source.CollisionGroup.Debris) {
			if ((contentsMask & Contents.Debris) == 0)
				return false;
		}
		return true;
	}

	public virtual bool TestCollision(in Ray ray, Contents mask, ref Trace trace) {
		return false;
	}

	public virtual bool TestHitboxes(in Ray ray, Contents contentsMask, ref Trace tr) {
		return false;
	}

	public BaseEntity GetRootMoveParent() {
		BaseEntity? entity = this;
		BaseEntity? parent = this.GetMoveParent();
		while (parent != null) {
			entity = parent;
			parent = entity.GetMoveParent();
		}
		return entity;
	}

	public void VPhysicsInitShadow(bool allowPhysicsMovement, bool allowPhysicsRotation, ref Solid solid) {
#if !CLIENT_DLL
		if (!VPhysicsInitSetup())
			return;

		if (GetSolid() == SolidType.None)
			return;

		Vector3 origin = GetAbsOrigin();
		QAngle angles = GetAbsAngles();
		IPhysicsObject? physicsObject;

		if (GetSolid() == SolidType.BBox) {
			float radius = 0.25f - DIST_EPSILON;
			Vector3 mins = WorldAlignMins() + new Vector3(radius, radius, radius);
			Vector3 maxs = WorldAlignMaxs() - new Vector3(radius, radius, radius);
			physicsObject = PhysModelCreateBox(this, mins, maxs, origin, false);
			angles = vec3_angle;
		}
		else if (GetSolid() == SolidType.OBB)
			physicsObject = PhysModelCreateOBB(this, CollisionProp().OBBMins(), CollisionProp().OBBMaxs(), origin, angles, false);
		else
			physicsObject = PhysModelCreate(this, GetModelIndex(), origin, angles, ref solid);

		if (physicsObject == null)
			return;

		VPhysicsSetObject(physicsObject);
		physicsObject.SetShadow(1e4f, 1e4f, allowPhysicsMovement, allowPhysicsRotation);
		physicsObject.UpdateShadow(origin, angles, false, 0);
#endif
	}
	public void VPhysicsInitShadow(bool allowPhysicsMovement, bool allowPhysicsRotation) => VPhysicsInitShadow(allowPhysicsMovement, allowPhysicsRotation, ref Unsafe.NullRef<Solid>());
	public virtual void VPhysicsDestroyObject() {
		if (PhysicsObject != null) {
#if !CLIENT_DLL
			PhysRemoveShadow(this);
#endif
			PhysDestroyObject(PhysicsObject, this);
			PhysicsObject = null;
		}
	}

	public void ApplyAbsVelocityImpulse(in Vector3 impulse) {
		if (impulse != vec3_origin) {
			Vector3 vecImpulse = impulse;

			// Safety check against receive a huge impulse, which can explode physics
			switch (CheckEntityVelocity(ref vecImpulse)) {
				case -1:
					Warning($"Discarding ApplyAbsVelocityImpulse({impulse.X},{impulse.Y},{impulse.Z}) on {GetDebugName()}\n");
					Assert(false);
					return;
				case 0:
					if (CheckEmitReasonablePhysicsSpew()) {
						Warning($"Clamping ApplyAbsVelocityImpulse({impulse.X},{impulse.Y},{impulse.Z}) on {GetDebugName()}\n");
					}
					break;
			}

			if (GetMoveType() == Source.MoveType.VPhysics)
				VPhysicsGetObject()!.AddVelocity(in vecImpulse, default);
			else {
				// NOTE: Have to use GetAbsVelocity here to ensure it's the correct value
				MathLib.VectorAdd(GetAbsVelocity(), vecImpulse, out Vector3 vecResult);
				SetAbsVelocity(vecResult);
			}
		}
	}
	public void ApplyLocalAngularVelocityImpulse(in Vector3 angImpulse) {
		if (angImpulse != vec3_origin) {
			// Safety check against receive a huge impulse, which can explode physics
			if (!IsEntityAngularVelocityReasonable(angImpulse)) {
				Warning($"Bad ApplyLocalAngularVelocityImpulse({angImpulse.X},{angImpulse.Y},{angImpulse.Z}) on {GetDebugName()}\n");
				Assert(false);
				return;
			}

			if (GetMoveType() == Source.MoveType.VPhysics)
				VPhysicsGetObject()!.AddVelocity(default, in angImpulse);
			else {
				MathLib.AngularImpulseToQAngle(angImpulse, out QAngle vecResult);
				MathLib.VectorAdd(GetLocalAngularVelocity(), vecResult, out Vector3 vec3Result);
				SetLocalAngularVelocity(vec3Result);
			}
		}
	}

	public void ApplyLocalVelocityImpulse(in Vector3 impulse) {
		// NOTE: Don't have to use GetVelocity here because local values
		// are always guaranteed to be correct, unlike abs values which may 
		// require recomputation
		if (impulse != vec3_origin) {
			Vector3 vecImpulse = impulse;

			// Safety check against receive a huge impulse, which can explode physics
			switch (CheckEntityVelocity(ref vecImpulse)) {
				case -1:
					Warning($"Discarding ApplyLocalVelocityImpulse({impulse.X},{impulse.Y},{impulse.Z}) on {GetDebugName()}\n");
					Assert(false);
					return;
				case 0:
					if (CheckEmitReasonablePhysicsSpew()) {
						Warning($"Clamping ApplyLocalVelocityImpulse({impulse.X},{impulse.Y},{impulse.Z}) on {GetDebugName()}\n");
					}
					break;
			}

			if (GetMoveType() == Source.MoveType.VPhysics) {
				VPhysicsGetObject()!.LocalToWorld(out Vector3 worldVel, vecImpulse);
				VPhysicsGetObject()!.AddVelocity(in worldVel, default);
			}
			else {
				InvalidatePhysicsRecursive(InvalidatePhysicsBits.VelocityChanged);
				Velocity += vecImpulse;
			}
		}
	}

	public void CheckHasThinkFunction(bool isThinking) {
		if (IsEFlagSet(EFL.NoThinkFunction) && isThinking) {
			RemoveEFlags(EFL.NoThinkFunction);
		}
		else if (!isThinking && !IsEFlagSet(EFL.NoThinkFunction) && !WillThink()) {
			AddEFlags(EFL.NoThinkFunction);
		}

#if !CLIENT_DLL
		SimThinkManager.g_SimThinkManager.EntityChanged(this);
#endif
	}

	public void CheckHasGamePhysicsSimulation() {
		bool isSimulating = WillSimulateGamePhysics();
		if (isSimulating != IsEFlagSet(EFL.NoGamePhysicsSimulation))
			return;

		if (isSimulating)
			RemoveEFlags(EFL.NoGamePhysicsSimulation);
		else
			AddEFlags(EFL.NoGamePhysicsSimulation);

#if !CLIENT_DLL
		SimThinkManager.g_SimThinkManager.EntityChanged(this);
#endif
	}

	public BASEPTR SetThink(Action? a) => ThinkSet(a == null ? null : _ => a(), 0, null);
	public BASEPTR SetContextThink(Action? a, TimeUnit_t b, ReadOnlySpan<char> context) => ThinkSet(a == null ? null : _ => a(), b, context);
	public BASEPTR? ThinkSet(BASEPTR? func, TimeUnit_t thinkTime, ReadOnlySpan<char> context) {
		if (context.IsEmpty) {
			FnThink = func;
			return FnThink;
		}

		int iIndex = GetIndexForThinkContext(context);
		if (iIndex == NO_THINK_CONTEXT)
			iIndex = RegisterThinkContext(context);

		var thinkFns = ThinkFunctions.AsSpan();

		thinkFns[iIndex].Think = func;
		if (thinkTime != 0) {
			int thinkTick = (thinkTime == TICK_NEVER_THINK) ? TICK_NEVER_THINK : TIME_TO_TICKS(thinkTime);
			thinkFns[iIndex].NextThinkTick = thinkTick;
			CheckHasThinkFunction(thinkTick == TICK_NEVER_THINK ? false : true);
		}

		return func;
	}

	private bool WillSimulateGamePhysics() {
		if (!IsPlayer()) {
			MoveType movetype = GetMoveType();

			if (movetype == Source.MoveType.None || movetype == Source.MoveType.VPhysics)
				return false;

#if !CLIENT_DLL
			if (movetype == Source.MoveType.Push && GetMoveDoneTime() <= 0)
				return false;
#endif
		}

		return true;
	}

	public void SetViewOffset(in Vector3 v) => ViewOffset = v;

	public void SetNextThink(int contextIndex, TimeUnit_t thinkTime) {
		int thinkTick = (thinkTime == TICK_NEVER_THINK) ? TICK_NEVER_THINK : TIME_TO_TICKS(thinkTime);

		if (contextIndex < 0)
			SetNextThink(thinkTime);
		else
			ThinkFunctions.AsSpan()[contextIndex].NextThinkTick = thinkTick;

		CheckHasThinkFunction(thinkTick == TICK_NEVER_THINK ? false : true);
	}

	public void SetNextThink(TimeUnit_t thinkTime, ReadOnlySpan<char> context = default) {
		int thinkTick = (thinkTime == TICK_NEVER_THINK) ? TICK_NEVER_THINK : TIME_TO_TICKS(thinkTime);

		// Are we currently in a think function with a context?
		int iIndex = 0;
		if (context.IsEmpty) {
			if (CurrentThinkContext != NO_THINK_CONTEXT) {
				Msg($"Warning: Setting base think function within think context {ThinkFunctions[CurrentThinkContext].Context}\n");
			}
			// Old system
			NextThinkTick = thinkTick;
			CheckHasThinkFunction(thinkTick == TICK_NEVER_THINK ? false : true);
			return;
		}
		else {
			// Find the think function in our list, and if we couldn't find it, register it
			iIndex = GetIndexForThinkContext(context);
			if (iIndex == NO_THINK_CONTEXT) {
				iIndex = RegisterThinkContext(context);
			}
		}

		// Old system
		ThinkFunctions.AsSpan()[iIndex].NextThinkTick = thinkTick;
		CheckHasThinkFunction(thinkTick == TICK_NEVER_THINK ? false : true);
	}

	public virtual Vector3 EarPosition() => EyePosition();

	public int RegisterThinkContext(ReadOnlySpan<char> context) {
		int iIndex = GetIndexForThinkContext(context);
		if (iIndex != NO_THINK_CONTEXT)
			return iIndex;

		// Make a new think func
		ThinkFunc sNewFunc = new();
		sNewFunc.Think = null;
		sNewFunc.NextThinkTick = 0;
		sNewFunc.Context = new string(context);

		// Insert it into our list
		ThinkFunctions.Add(sNewFunc);
		return ThinkFunctions.Count - 1;
	}

	public int GetIndexForThinkContext(ReadOnlySpan<char> context) {
		var thinkFunctions = ThinkFunctions.AsSpan();
		for (int i = 0; i < thinkFunctions.Length; i++)
			if (0 == strncmp(thinkFunctions[i].Context, context, MAX_CONTEXT_LENGTH))
				return i;

		return NO_THINK_CONTEXT;
	}


	public Contents GetWaterType() {
		Contents outVal = 0;
		if ((WaterType & 1) != 0)
			outVal |= Contents.Water;
		if ((WaterType & 2) != 0)
			outVal |= Contents.Slime;
		return outVal;
	}

	public static BasePlayer? GetPredictionPlayer() => PredictionPlayer;
	public static void SetPredictionPlayer(BasePlayer? player) => PredictionPlayer = player;
	public static int GetPredictionRandomSeed()
#if GAME_DLL
		=> PredictionRandomSeed; // todo: this is more complex
#else
		=> PredictionRandomSeed;
#endif
	public static void SetPredictionRandomSeed(in UserCmd cmd) {
		if (Unsafe.IsNullRef(in cmd)) {
			PredictionRandomSeed = -1;
			return;
		}

		PredictionRandomSeed = cmd.RandomSeed;
#if GAME_DLL
		// todo: predictionrandomseedserver, ServerRandomSeed, etc
#endif
	}

	public BasePlayer? GetSimulatingPlayer() => PlayerSimulationOwner.Get();
	public virtual Vector3 WorldSpaceCenter() => CollisionProp().WorldSpaceCenter();

	public void SetPlayerSimulated(BasePlayer owner) {
		b_IsPlayerSimulated = true;
		owner.AddToPlayerSimulationList(owner);
		PlayerSimulationOwner.Set(owner);
	}

	public void UnsetPlayerSimulated() {
		PlayerSimulationOwner.Get()?.RemoveFromPlayerSimulationList(this);
		PlayerSimulationOwner.Set(null);
		b_IsPlayerSimulated = false;
	}



	public virtual void SetEffects(EntityEffects effects) {
		if (Effects != (int)effects) {
			Effects = (int)effects;
#if !CLIENT_DLL
			DispatchUpdateTransmitState();
#else
			UpdateVisibility();
#endif
		}
	}
	public virtual void AddEffects(EntityEffects effects) {
		Effects |= (int)effects;
		if ((effects & EntityEffects.NoDraw) != 0) {
#if !CLIENT_DLL
			DispatchUpdateTransmitState();
#else
			UpdateVisibility();
#endif
		}
	}

	public void SetWaterType(Contents contents) {
		WaterType = 0;
		if ((contents & Contents.Water) != 0) WaterType |= 1;
		if ((contents & Contents.Slime) != 0) WaterType |= 2;
	}

	public virtual void RemoveEffects(EntityEffects effects) {
		Effects &= ~(int)effects;
		if ((effects & EntityEffects.NoDraw) != 0) {
#if !CLIENT_DLL
			NetworkProp().MarkPVSInformationDirty();
			DispatchUpdateTransmitState();
#else
			UpdateVisibility();
#endif
		}
	}


	public bool IsEffectActive(EntityEffects fx) {
		return ((EntityEffects)Effects & fx) != 0;
	}

	public void FollowEntity(BaseEntity? baseEntity, bool boneMerge = true) {
		if (baseEntity != null) {
			SetParent(baseEntity);
			SetMoveType(Source.MoveType.None);

			if (boneMerge)
				AddEffects(EntityEffects.BoneMerge);

			AddSolidFlags(SolidFlags.NotSolid);
			SetLocalOrigin(vec3_origin);
			SetLocalAngles(vec3_angle);
		}
		else
			StopFollowingEntity();
	}

	public void StopFollowingEntity() {
#if CLIENT_DLL
		Assert(IsFollowingEntity());
#else
		if (!IsFollowingEntity())
			return;
#endif

		SetParent(null);
		RemoveEffects(EntityEffects.BoneMerge);
		RemoveSolidFlags(SolidFlags.NotSolid);
		SetMoveType(Source.MoveType.None);

#if GAME_DLL
		CollisionRulesChanged();
#endif
	}

	public EntityFlags GetFlags() => (EntityFlags)flags;
	public MoveType GetMoveType() => (MoveType)MoveType;
	public MoveCollide GetMoveCollide() => (MoveCollide)MoveCollide;
	public CollisionGroup GetCollisionGroup() => (CollisionGroup)CollisionGroup;

	public void SetCollisionGroup(CollisionGroup collisionGroup) {
		if ((CollisionGroup)CollisionGroup != collisionGroup) {
			CollisionGroup = (int)collisionGroup;
			CollisionRulesChanged();
		}
	}

	IPhysicsObject[] CollisionRulesChanged_list = new IPhysicsObject[VPHYSICS_MAX_OBJECT_LIST_COUNT];
	public void CollisionRulesChanged() {
		if (VPhysicsGetObject() != null) {
			if (PhysIsInCallback()) {
				Warning("Changing collision rules within a callback is likely to cause crashes!\n");
				Assert(false);
			}
			int count = VPhysicsGetObjectList(CollisionRulesChanged_list);
			for (int i = 0; i < count; i++)
				CollisionRulesChanged_list[i].RecheckCollisionFilter();

			Array.Clear(CollisionRulesChanged_list);
		}
	}

	public void SetSimulatedEveryTick(bool sim) {
		if (SimulatedEveryTick != sim) {
			SimulatedEveryTick = sim;
#if CLIENT_DLL
			Interp_UpdateInterpolationAmounts(ref GetVarMapping());
#endif
		}
	}

	public void SetAnimatedEveryTick(bool anim) {
		if (AnimatedEveryTick != anim) {
			AnimatedEveryTick = anim;
#if CLIENT_DLL
			Interp_UpdateInterpolationAmounts(ref GetVarMapping());
#endif
		}
	}

	public TimeUnit_t GetAnimTime() => AnimTime;
	public TimeUnit_t GetSimulationTime() => SimulationTime;

	public void SetAnimTime(TimeUnit_t time) => AnimTime = time;
	public void SetSimulationTime(TimeUnit_t time) => SimulationTime = time;

	public virtual void PhysicsUpdate(IPhysicsObject? physicsObject) {

	}

	const double MaxEntityEulerAngle = 360.0 * 1000.0f;
	internal static bool IsEntityCoordinateReasonable(vec_t c) {
		float r = k_flMaxEntityPosCoord;
		return c > -r && c < r;

	}
	internal static bool IsEntityPositionReasonable(Vector3 v) {
		float r = k_flMaxEntityPosCoord;
		return
			v.X > -r && v.X < r &&
			v.Y > -r && v.Y < r &&
			v.Z > -r && v.Z < r;
	}
	internal static bool IsEntityQAngleReasonable(QAngle q) {
		float r = k_flMaxEntityEulerAngle;
		return
			q.X > -r && q.X < r &&
			q.Y > -r && q.Y < r &&
			q.Z > -r && q.Z < r;
	}

	public static bool IsEntityQAngleVelReasonable(in QAngle q) {
		float r = k_flMaxEntitySpinRate;
		return
			q.X > -r && q.X < r &&
			q.Y > -r && q.Y < r &&
			q.Z > -r && q.Z < r;
	}
	internal static bool IsEntityAngularVelocityReasonable(Vector3 q) {
		float r = k_flMaxEntitySpinRate;
		return
			q.X > -r && q.X < r &&
			q.Y > -r && q.Y < r &&
			q.Z > -r && q.Z < r;
	}

	internal static short PrecacheScriptSound(ReadOnlySpan<char> sound) {
		return g_SoundEmitterSystem.PrecacheScriptSound(sound);
	}

	public static void PrefetchScriptSound(ReadOnlySpan<char> soundname) => g_SoundEmitterSystem.PrefetchScriptSound(soundname);

	public static float GetSoundDuration(ReadOnlySpan<char> soundname, ReadOnlySpan<char> actormodel) {
		ReadOnlySpan<char> wavname = !stristr(soundname, ".wav").IsEmpty || !stristr(soundname, ".mp3").IsEmpty
			? soundname
			: soundemitterbase.GetWavFileForSound(soundname, actormodel);
		return (float)enginesound.GetSoundDuration(SoundCharsUtils.SkipSoundChars(wavname));
	}

	public static bool PrecacheSound(ReadOnlySpan<char> name) {
#if GAME_DLL
		if (!IsPrecacheAllowed())
			if (!enginesound.IsSoundPrecached(name))
				Warning($"Late precache of {name}\n");
#endif
		return enginesound.PrecacheSound(name, true);
	}

	public static void PrefetchSound(ReadOnlySpan<char> name) => enginesound.PrefetchSound(name);
	public virtual void ParseMapData(EntityMapData mapData) {
		// The map data (and the parser) are byte-based (C++ char*); decode each key/value to ASCII
		// char spans here so KeyValue can work in ReadOnlySpan<char>.
		Span<byte> keyNameBytes = stackalloc byte[EntityMapData.MAPKEY_MAXLENGTH];
		Span<byte> valueBytes = stackalloc byte[EntityMapData.MAPKEY_MAXLENGTH];
		Span<char> keyName = stackalloc char[EntityMapData.MAPKEY_MAXLENGTH];
		Span<char> value = stackalloc char[EntityMapData.MAPKEY_MAXLENGTH];

#if DEBUG && GAME_DLL
		// todo later: ValidateDataDescription();
#endif

		// loop through all keys in the data block and pass the info back into the object
		if (mapData.GetFirstKey(keyNameBytes, valueBytes)) {
			do {
				int kl = Encoding.ASCII.GetChars(keyNameBytes[..MapEntity.StrLen(keyNameBytes)], keyName);
				int vl = Encoding.ASCII.GetChars(valueBytes[..MapEntity.StrLen(valueBytes)], value);
				KeyValue(keyName[..kl], value[..vl]);
			}
			while (mapData.GetNextKey(keyNameBytes, valueBytes));
		}
	}
	public void SetRenderColor(byte r, byte g, byte b) => ColorRender = new Color(r, g, b, ColorRender.A);
	public void SetRenderColor(byte r, byte g, byte b, byte a) => ColorRender = new Color(r, g, b, a);
	public void SetRenderColorA(byte a) => ColorRender = new Color(ColorRender.R, ColorRender.G, ColorRender.B, a);

	public virtual bool KeyValue(ReadOnlySpan<char> szKeyName, ReadOnlySpan<char> szValue) {
		//!! temp hack, until worldcraft is fixed
		// strip the # tokens from (duplicate) key names
		ReadOnlySpan<char> key = szKeyName;
		int hash = key.IndexOf('#');
		if (hash >= 0)
			key = key[..hash];

		if (FStrEq(key, "rendercolor") || FStrEq(key, "rendercolor32")) {
			Util.StringToColor32(out Color tmp, szValue);
			SetRenderColor(tmp.R, tmp.G, tmp.B);
			// don't copy alpha, legacy support uses renderamt
			return true;
		}

		if (FStrEq(key, "renderamt")) {
			SetRenderColorA((byte)atoi(szValue));
			return true;
		}

		if (FStrEq(key, "disableshadows")) {
			if (atoi(szValue) != 0)
				AddEffects(EntityEffects.NoShadow);
			return true;
		}

		if (FStrEq(key, "mins")) {
			Vector3 mins = default;
			UTIL_StringToVector(mins.Base(), szValue);
			CollisionProp().SetCollisionBounds(mins, CollisionProp().OBBMaxs());
			return true;
		}

		if (FStrEq(key, "maxs")) {
			Vector3 maxs = default;
			UTIL_StringToVector(maxs.Base(), szValue);
			CollisionProp().SetCollisionBounds(CollisionProp().OBBMins(), maxs);
			return true;
		}

		if (FStrEq(key, "disablereceiveshadows")) {
			if (atoi(szValue) != 0)
				AddEffects(EntityEffects.NoReceiveShadow);
			return true;
		}

		if (FStrEq(key, "nodamageforces")) {
			if (atoi(szValue) != 0)
				AddEFlags(EFL.NoDamageForces);
			return true;
		}

		// Fix up single angles
		if (FStrEq(key, "angle")) {
			ref readonly QAngle localAngles = ref GetLocalAngles();

			float y = strtof(szValue, out _);
			string szBuf;
			if (y >= 0)
				szBuf = $"{localAngles.X} {y} {localAngles.Z}";
			else if ((int)y == -1)
				szBuf = "-90 0 0";
			else
				szBuf = "90 0 0";

			// Do this so inherited classes looking for 'angles' don't have to bother with 'angle'
			return KeyValue(key, szBuf);
		}

		// NOTE: Have to do these separate because they set two values instead of one
		if (FStrEq(key, "angles")) {
			QAngle angles = default;
			UTIL_StringToVector(angles.Base(), szValue);

			// If you're hitting this assert, it's probably because you're
			// calling SetLocalAngles from within a KeyValues method.. use SetAbsAngles instead!
			Assert((GetMoveParent() == null) && !IsEFlagSet(EFL.DirtyAbsTransform));
			SetAbsAngles(angles);
			return true;
		}

		if (FStrEq(key, "origin")) {
			Vector3 vecOrigin = default;
			UTIL_StringToVector(vecOrigin.Base(), szValue);

			// If you're hitting this assert, it's probably because you're
			// calling SetLocalOrigin from within a KeyValues method.. use SetAbsOrigin instead!
			Assert((GetMoveParent() == null) && !IsEFlagSet(EFL.DirtyAbsTransform));
			SetAbsOrigin(vecOrigin);
			return true;
		}

#if GAME_DLL
		if (FStrEq(key, "targetname")) {
			Name = new string(szValue); // m_iName = AllocPooledString(szValue)
			return true;
		}

		if (FStrEq(key, "model")) {
			SetModelName(szValue); // DEFINE_KEYFIELD( m_ModelName, "model" )
			return true;
		}

		for (DataMap? dmap = GetDataDescMap(); dmap != null; dmap = dmap.BaseMap)
			if (SaveRestoreGameDLL.ParseKeyvalue(this, dmap.DataDesc, dmap.DataNumFields, key, szValue))
				return true;
#endif

		// key hasn't been handled
		return false;
	}


	public static float k_flMaxEntityPosCoord = MAX_COORD_FLOAT;
	public static float k_flMaxEntityEulerAngle = 360.0f * 1000.0f; // really should be restricted to +/-180, but some code doesn't adhere to this.  let's just trap NANs, etc
																	// Sometimes the resulting computed speeds are legitimately above the original
																	// constants; use bumped up versions for the downstream validation logic to
																	// account for this.
	public static float k_flMaxEntitySpeed = k_flMaxVelocity * 2.0f;
	public static float k_flMaxEntitySpinRate = k_flMaxAngularVelocity * 10.0f;
	static double s_LastEntityReasonableEmitTime;
	public static bool CheckEmitReasonablePhysicsSpew() {
		// Reported recently?
		double now = Platform.Time;
		if (now >= s_LastEntityReasonableEmitTime && now < s_LastEntityReasonableEmitTime + 5.0) {
			// Already reported recently
			return false;
		}

		// Not reported recently.  Report it now
		s_LastEntityReasonableEmitTime = now;
		return true;
	}
	public static int CheckEntityVelocity(ref Vector3 v) {
		float r = k_flMaxEntitySpeed;
		if (
			v.X > -r && v.X < r &&
			v.Y > -r && v.Y < r &&
			v.Z > -r && v.Z < r) {
			// The usual case.  It's totally reasonable
			return 1;
		}
		float speed = v.Length();
		if (speed < k_flMaxEntitySpeed * 100.0f) {
			// Sort of suspicious.  Clamp it
			v *= k_flMaxEntitySpeed / speed;
			return 0;
		}

		// A terrible, horrible, no good, very bad velocity.
		return -1;
	}
}

#endif
