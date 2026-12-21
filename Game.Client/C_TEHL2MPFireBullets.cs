using Game.Shared;

using Source;
using Source.Common;
using Source.Common.Engine;
using Source.Common.Formats.BSP;

using System.Numerics;
namespace Game.Client;
[NetworkName("CTEHL2MPFireBullets", NoBase = true)]
public partial class C_TEHL2MPFireBullets : C_BaseTempEntity
{
	[NetworkTable]
	public static readonly NetworkProp[] Props = [
		new(nameof(Origin)) { Bits = 0, Flags = PropFlags.Coord },
		new(nameof(Dir)) { Bits = 0, Flags = PropFlags.NoScale },
		new(nameof(AmmoID)) { Bits = 5, Flags = PropFlags.Unsigned },
		new(nameof(Seed)) { Bits = 8, Flags = PropFlags.Unsigned },
		new(nameof(Shots)) { Bits = 5, Flags = PropFlags.Unsigned },
		new(nameof(Player)) { Bits = 6, Flags = PropFlags.Unsigned },
		new(nameof(Spread)) { Bits = 10, Low = 0, High = 1 },
		new(nameof(DoImpacts)) { Bits = 1, Flags = PropFlags.Unsigned },
		new(nameof(DoTracers)) { Bits = 1, Flags = PropFlags.Unsigned },
		new(nameof(TracerType)) { Encoding = NetEncoding.String },
		new(nameof(SpreadY)) { Bits = 10, Low = 0, High = 1 },
	];

	[NetworkVar("m_vecOrigin")]
	public Vector3 Origin;
	[NetworkVar("m_vecDir")]
	public Vector3 Dir;
	[NetworkVar("m_iAmmoID")]
	public int AmmoID;
	[NetworkVar("m_iSeed")]
	public int Seed;
	[NetworkVar("m_iShots")]
	public int Shots;
	[NetworkVar("m_iPlayer")]
	public int Player;
	[NetworkVar("m_flSpread")]
	public float Spread;
	[NetworkVar("m_bDoImpacts")]
	public int DoImpacts;
	[NetworkVar("m_bDoTracers")]
	public int DoTracers;
	[NetworkVar("m_TracerType")]
	public InlineArray512<char> TracerType;
	[NetworkVar("m_flSpreadY")]
	public float SpreadY;

	struct TraceFilterSkipPlayerAndViewModelOnly : ITraceFilter
	{
		public readonly bool ShouldHitEntity(IHandleEntity serverEntity, Contents contentsMask) {
			C_BaseEntity? entity = EntityFromEntityHandle(serverEntity);
			if (entity != null && (entity is C_BaseViewModel || entity is C_BasePlayer))
				return false;
			else
				return true;
		}
	}

	public void CreateEffects() {
		AmmoDef? ammoDef = GetAmmoDef();

		if (ammoDef == null)
			return;

		C_BaseEntity? ent = cl_entitylist.GetEnt(Player);

		if (ent != null) {
			C_BasePlayer? player = ent as C_BasePlayer;

			if (player != null && player.GetActiveWeapon() != null) {
				C_BaseCombatWeapon? wpn = player.GetActiveWeapon();

				if (wpn != null) {
					int seed = Seed;

					ShotManipulator manipulator = new(Dir);

					for (int shot = 0; shot < Shots; shot++) {
						RandomSeed(seed);

						Vector3 vecDir = manipulator.ApplySpread(new Vector3(Spread, SpreadY, Spread));
						Vector3 vecEnd = Origin + vecDir * MAX_TRACE_LENGTH;
						Trace tr;
						TraceFilterSkipPlayerAndViewModelOnly traceFilter = default;

						if (Shots > 1 && (shot % 2) != 0)
							Util.TraceHull(Origin, vecEnd, new Vector3(-3, -3, -3), new Vector3(3, 3, 3), Mask.Shot, ref traceFilter, out tr);
						else
							Util.TraceLine(Origin, vecEnd, Mask.Shot, ref traceFilter, out tr);

						if (DoTracers != 0) {
							ReadOnlySpan<char> tracerName = wpn.GetTracerType();

							EffectData data = new();
							data.Start = tr.StartPos;
							data.Origin = tr.EndPos;
							data.Entity = wpn.GetRefEHandle();
							data.Scale = 0.0f;
							data.Flags |= (int)TracerFlags.UseAttachment;
							data.AttachmentIndex = 1;

							if (!tracerName.IsEmpty)
								DispatchEffect(tracerName, data);
							else
								DispatchEffect("Tracer", data);
						}

						if (DoImpacts != 0)
							wpn.DoImpactEffect(ref tr, ammoDef.DamageType(AmmoID));

						seed++;
					}
				}
			}
		}
	}

	public override void PostDataUpdate(DataUpdateType updateType) {
		if (DoTracers != 0 || DoImpacts != 0)
			CreateEffects();
	}
}
