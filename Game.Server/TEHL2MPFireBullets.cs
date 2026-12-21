using Source.Common;
using Source;
using Game.Shared;
using System.Numerics;
namespace Game.Server;
[NetworkName("CTEHL2MPFireBullets", NoBase = true)]
public partial class TEHL2MPFireBullets(ReadOnlySpan<char> name) : BaseTempEntity(name)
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
	public InlineArray256<char> TracerType;
	[NetworkVar("m_flSpreadY")]
	public float SpreadY;

}

public static partial class TempEnts
{
	public const int NUM_BULLET_SEED_BITS = 8;

	static readonly TEHL2MPFireBullets g_TEHL2MPFireBullets = new("Shotgun Shot");

	public static void TE_HL2MPFireBullets(int playerIndex, in Vector3 origin, in Vector3 dir, int ammoID, int seed, int shots, float spread, float spreadY, bool doTracers, bool doImpacts) {
		PASFilter filter = new(origin);
		filter.UsePredictionRules();

		g_TEHL2MPFireBullets.Player = playerIndex;
		g_TEHL2MPFireBullets.Origin = origin;
		g_TEHL2MPFireBullets.Dir = dir;
		g_TEHL2MPFireBullets.Seed = seed;
		g_TEHL2MPFireBullets.Shots = shots;
		g_TEHL2MPFireBullets.Spread = spread;
		g_TEHL2MPFireBullets.SpreadY = spreadY;
		g_TEHL2MPFireBullets.AmmoID = ammoID;
		g_TEHL2MPFireBullets.DoTracers = doTracers ? 1 : 0;
		g_TEHL2MPFireBullets.DoImpacts = doImpacts ? 1 : 0;

		Assert(seed < (1 << NUM_BULLET_SEED_BITS));

		g_TEHL2MPFireBullets.Create(ref filter, 0);
	}
}
