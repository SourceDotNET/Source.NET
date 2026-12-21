namespace Source.Engine;

using Source.Common.Bitbuffers;
using Source.Common.Commands;
using Source.Common.Engine;
using Source.Common.Networking;
using Source.Engine.Server;

using System;
using System.Diagnostics;

using static Source.Dbg;


public class NetworkStringTableItem
{
#if GMOD_DLL
	public const int MAX_USERDATA_BITS = 19; // RaphaelIT7: Unlike all other source games, gmod has this at 19 bits! Rubat probably did this for the singleplayer client lua files workaround
#else
	public const int MAX_USERDATA_BITS = 14;
#endif
	public const int MAX_USERDATA_SIZE = 1 << MAX_USERDATA_BITS;

	public class ItemChange
	{
		public int Tick { get; set; }
		public int Length { get; set; }
		public byte[] Data { get; set; } = Array.Empty<byte>();
	}

	public byte[]? UserData;
	public int UserDataLength;
	public int TickChanged;
	public int TickCreated;
	public List<ItemChange>? ChangeList;

	public int GetTickChanged() => TickChanged;

	public NetworkStringTableItem() {
		UserData = null;
		UserDataLength = 0;
		TickChanged = -1;
		TickCreated = -1;
	}

	public void EnableChangeHistory() {
		ChangeList ??= new List<ItemChange>();
	}

	public void UpdateChangeList(int tick, int length, byte[] userData) {
		if (ChangeList == null)
			return;

		ChangeList.Add(new ItemChange {
			Tick = tick,
			Length = length,
			Data = userData[..length]
		});
	}

	public int RestoreTick(int tick) {
		if (ChangeList == null)
			return -1;

		foreach (var change in ChangeList) {
			if (change.Tick == tick) {
				UserData = change.Data[..change.Length];
				UserDataLength = change.Length;
				TickChanged = tick;
				return tick;
			}
		}

		return -1;
	}

	public bool SetUserData(int tick, int length, ReadOnlySpan<byte> userData) {
		if (length > MAX_USERDATA_SIZE)
			throw new ArgumentOutOfRangeException(nameof(length), "Length exceeds MAX_USERDATA_SIZE");

		if (userData.IsEmpty || length == 0) {
			UserData = null;
			UserDataLength = 0;
		}
		else {
			UserData = new byte[length];
			userData.ClampedCopyTo(UserData);
			UserDataLength = length;
		}

		TickChanged = tick;
		return true;
	}

	public byte[]? GetUserData(out int length) {
		length = UserDataLength;
		return UserData;
	}
}

public interface INetworkStringDict
{
	public int Count();
	public void Purge();
	public string String(int index);
	public bool IsValidIndex(int index);
	public int Insert(ReadOnlySpan<char> pString);
	public int Find(ReadOnlySpan<char> pString);
	public NetworkStringTableItem Element(int index);
};

public class NetworkStringFilenameDict : INetworkStringDict
{
	readonly Dictionary<FileNameHandle_t, NetworkStringTableItem> Items = [];

	public int Count() => Items.Count;

	public NetworkStringTableItem Element(int index) {
		throw new NotImplementedException();
	}

	public int Find(ReadOnlySpan<char> pString) {
		throw new NotImplementedException();
	}

	public int Insert(ReadOnlySpan<char> pString) {
		throw new NotImplementedException();
	}

	public bool IsValidIndex(int index) {
		throw new NotImplementedException();
	}

	public void Purge() {
		throw new NotImplementedException();
	}

	public string String(int index) {
		throw new NotImplementedException();
	}
}
public class NetworkStringDict : INetworkStringDict
{
	private readonly Dictionary<string, int> Indices = new(StringComparer.OrdinalIgnoreCase);
	private readonly List<string> Keys = new();
	private readonly List<NetworkStringTableItem> Items = new();

	private readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> IndicesBySpan;

	public NetworkStringDict() => IndicesBySpan = Indices.GetAlternateLookup<ReadOnlySpan<char>>();

	public int Count() => Keys.Count;

	public void Purge() {
		Indices.Clear();
		Keys.Clear();
		Items.Clear();
	}

	public string String(int index) {
		if (!IsValidIndex(index))
			throw new IndexOutOfRangeException();

		return Keys[index];
	}

	public bool IsValidIndex(int index) => index >= 0 && index < Keys.Count;

	public int Insert(ReadOnlySpan<char> value) {
		if (IndicesBySpan.TryGetValue(value, out int index))
			return index;

		string key = new(value);

		index = Keys.Count;
		Indices[key] = index;
		Keys.Add(key);
		Items.Add(new NetworkStringTableItem());

		return index;
	}

	public int Find(ReadOnlySpan<char> value) => IndicesBySpan.TryGetValue(value, out int index) ? index : -1;

	public NetworkStringTableItem Element(int index) {
		if (!IsValidIndex(index))
			throw new IndexOutOfRangeException();

		return Items[index];
	}
}

public class NetworkStringTable : INetworkStringTable
{
	private int TableID;
	private string TableName;
	private int MaxEntries;
	private int EntryBits;
	private int TickCount;
	internal int LastChangedTick;
	internal int LastFullChangedTick;

	private bool ChangeHistoryEnabled;
	private bool Locked;
	private bool AllowClientSideAddString;
	private bool UserDataFixedSize;
	private bool IsFilenames;

	private int UserDataSize;
	private int UserDataSizeBits;

	private object? CallbackObject = null;
	private StringChangedDelegate? ChangeFunc = null;
	private FullUpdateCallback? FullUpdateFunc = null;
	private INetworkStringTable? MirrorTable = null;

	private INetworkStringDict Items;
	private INetworkStringDict? ItemsClientSide;

	private const int SUBSTRING_BITS = 5;
	private const int MAX_ENTRY_LENGTH = 1024;

	public NetworkStringTable(int tableID, ReadOnlySpan<char> tableName, int maxEntries, int userdatafixedsize, int userdatanetworkbits, bool bIsFilenames) {
		AllowClientSideAddString = false;
		TableID = tableID;
		TableName = new(tableName);
		MaxEntries = maxEntries;
		EntryBits = (int)Math.Log2(maxEntries);
		UserDataFixedSize = userdatafixedsize != 0;
		UserDataSize = userdatafixedsize;
		UserDataSizeBits = userdatanetworkbits;

		if (UserDataSizeBits > NetworkStringTableItem.MAX_USERDATA_BITS)
			Host.Error($"String tables user data bits restricted to {NetworkStringTableItem.MAX_USERDATA_SIZE} bits, requested {UserDataSizeBits} is too large\n");

		if (UserDataSize > NetworkStringTableItem.MAX_USERDATA_SIZE)
			Host.Error("String tables user data size restricted to {NetworkStringTableItem.MAX_USERDATA_SIZE} bytes, requested {UserDataSizeBits} is too large\n");

		if ((1 << EntryBits) != maxEntries)
			Host.Error($"String tables must be powers of two in size!, {maxEntries} is not a power of 2\n");

		if (bIsFilenames) {
			IsFilenames = true;
			Items = new NetworkStringFilenameDict();
		}
		else {
			IsFilenames = false;
			Items = new NetworkStringDict();
		}
	}

	public int GetTableId() {
		return TableID;
	}

	public ReadOnlySpan<char> GetTableName() {
		return TableName;
	}

	public int GetNumStrings() {
		return Items.Count();
	}

	public int GetMaxStrings() {
		return MaxEntries;
	}

	public int GetEntryBits() {
		return EntryBits;
	}

	public void SetTick(int iTick) {
		TickCount = iTick;
	}

	public bool ChangedSinceTick(int iTick) {
		return LastChangedTick > iTick;
	}

	public int AddString(bool isServer, ReadOnlySpan<char> value, int length, ReadOnlySpan<byte> userData = default) {
		if (Locked)
			DevMsg($"Warning! CNetworkStringTable::AddString: adding '{value}' while locked.\n");
		value = value.SliceNullTerminatedString();
		int i = Items.Find(value);
		if (!isServer && Items.IsValidIndex(i) && ItemsClientSide == null) {
			isServer = true;
		}

		bool bHasChanged = false;
		NetworkStringTableItem? item = null;
		if (!isServer && ItemsClientSide != null) {
			i = ItemsClientSide.Find(value);
			if (!ItemsClientSide.IsValidIndex(i)) {
				if (ItemsClientSide.Count() >= (uint)GetMaxStrings()) {
					ConMsg($"Warning:  Table {GetTableName()} is full, can't add {value}\n");
					return INetworkStringTable.INVALID_STRING_INDEX;
				}

				i = ItemsClientSide.Insert(value);
				item = ItemsClientSide.Element(i);
				item.TickChanged = TickCount;
				item.TickCreated = TickCount;

				if (ChangeHistoryEnabled) {
					item.EnableChangeHistory();
				}

				bHasChanged = true;
			}
			else {
				item = ItemsClientSide.Element(i);
				bHasChanged = false;
			}

			if (length > -1 && item.SetUserData(TickCount, length, userData)) {
				bHasChanged = true;
			}

			if (bHasChanged && !ChangeHistoryEnabled) {
				DataChanged(-i, item);
			}

			i = -i;
		}
		else {
			i = Items.Find(value);

			if (!Items.IsValidIndex(i)) {
				if (Items.Count() >= (uint)GetMaxStrings()) {
					ConMsg($"Warning:  Table {GetTableName()} is full, can't add {value}\n");
					return INetworkStringTable.INVALID_STRING_INDEX;
				}

				i = Items.Insert(value);
				item = Items.Element(i);
				item.TickChanged = TickCount;
				item.TickCreated = TickCount;

				if (ChangeHistoryEnabled) {
					item.EnableChangeHistory();
				}

				bHasChanged = true;
			}
			else {
				item = Items.Element(i);
				bHasChanged = false;
			}

			if (length > -1 && item.SetUserData(TickCount, length, userData)) {
				bHasChanged = true;
			}

			if (bHasChanged && !ChangeHistoryEnabled) {
				DataChanged(i, item);
			}
		}

		return i;
	}

	public ReadOnlySpan<char> GetString(int stringNumber) {
		INetworkStringDict dict = Items;
		if (ItemsClientSide != null && stringNumber < -1) {
			dict = ItemsClientSide;
			stringNumber = -stringNumber;
		}

		if (dict.IsValidIndex(stringNumber)) {
			return dict.String(stringNumber);
		}

		return null;
	}

	public void SetStringUserData(int stringNumber, int length, ReadOnlySpan<byte> userData) {
		if (Locked)
			DevMsg($"Warning! CNetworkStringTable::SetStringUserData ({GetTableName()}): changing entry {stringNumber} while locked.\n");

		INetworkStringDict dict = Items;
		int saveStringNumber = stringNumber;
		if (ItemsClientSide != null && stringNumber < -1) {
			dict = ItemsClientSide;
			stringNumber = -stringNumber;
		}

		NetworkStringTableItem p = dict.Element(stringNumber);
		if (p.SetUserData(TickCount, length, userData)) {
			DataChanged(saveStringNumber, p);
		}
	}

	public byte[]? GetStringUserData(int stringNumber) {
		INetworkStringDict dict = Items;
		if (ItemsClientSide != null && stringNumber < -1) {
			dict = ItemsClientSide;
			stringNumber = -stringNumber;
		}

		NetworkStringTableItem p = dict.Element(stringNumber);
		byte[]? bytes = p.GetUserData(out int length);
		if (bytes == null)
			return null;

		return bytes[..length];
	}

	public int FindStringIndex(ReadOnlySpan<char> value) {
		int i = Items.Find(value);
		if (Items.IsValidIndex(i))
			return i;

		return INetworkStringTable.INVALID_STRING_INDEX;
	}

	public void SetStringChangedCallback(object? context, StringChangedDelegate callback) {
		ChangeFunc = callback;
		CallbackObject = context;
	}

	public void EnableRollback() {
		// stringtable must be empty 
		if (Items.Count() == 0)
			ChangeHistoryEnabled = true;
	}

	public void SetMirrorTable(INetworkStringTable mirrorTable) => MirrorTable = mirrorTable;

	private void DataChanged(int stringNumber, NetworkStringTableItem item) {
		LastChangedTick = TickCount;

		if (ChangeFunc != null) {
			int userDataSize;
			Span<byte> pUserData = item.GetUserData(out userDataSize);
			// Ignore it's yapping, when this is called GetString should always return a valid thing.
			ChangeFunc(CallbackObject, this, stringNumber, GetString(stringNumber), pUserData);
		}
	}

	public void SetAllowClientSideAddString(bool allowClientSideAddString) {
		if (allowClientSideAddString == AllowClientSideAddString)
			return;

		AllowClientSideAddString = allowClientSideAddString;
		if (ItemsClientSide != null) {
			ItemsClientSide = null;
		}

		if (AllowClientSideAddString) {
			ItemsClientSide = new NetworkStringDict();
			ItemsClientSide.Insert("___clientsideitemsplaceholder0___");
			ItemsClientSide.Insert("___clientsideitemsplaceholder1___");
		}
	}

	public void Dump() {
		ConMsg($"Table {GetTableName()}\n");
		ConMsg($"  {GetNumStrings()}/{GetMaxStrings()} items\n");
		for (int i = 0; i < GetNumStrings(); i++)
			ConMsg($"  {i} : {GetString(i)}\n");

		if (ItemsClientSide != null)
			for (int i = 0; i < ItemsClientSide.Count(); i++)
				ConMsg($"  (c){i} : {ItemsClientSide.String(i)}\n");

		ConMsg("\n");
	}

	bool IsUserDataFixedSize() {
		return UserDataFixedSize;
	}

	int GetUserDataSize() {
		return UserDataSize;
	}

	int GetUserDataSizeBits() {
		return UserDataSizeBits;
	}

	public void ParseUpdate(bf_read buf, int entries) {
		int lastEntry = -1;
		List<string> history = new();
		for (int i = 0; i < entries; i++) {
			int entryIndex = lastEntry + 1;
			if (buf.ReadOneBit() == 0) {
				entryIndex = (int)buf.ReadUBitLong(GetEntryBits());
			}

			lastEntry = entryIndex;
			if (entryIndex < 0 || entryIndex >= GetMaxStrings()) {
				Host.Error($"Server sent bogus string index {entryIndex} for table {GetTableName()}\n");
				continue;
			}

			string? pEntry = null;
			string? substr = null;
			if (buf.ReadOneBit() != 0) {
				bool isSubstring = buf.ReadOneBit() != 0;
				if (isSubstring) {
					uint index = buf.ReadUBitLong(5);
					uint bytesToCopy = buf.ReadUBitLong(SUBSTRING_BITS);
					if (index >= history.Count) {
						Host.Error($"Server sent bogus substring index {entryIndex} for table {GetTableName()}\n");
						continue;
					}

					string baseStr = history[(int)index];
					string prefix = baseStr.Substring(0, Math.Min((int)bytesToCopy, baseStr.Length));
					buf.ReadString(out substr, MAX_ENTRY_LENGTH);
					pEntry = prefix + substr;
				}
				else {
					buf.ReadString(out pEntry, MAX_ENTRY_LENGTH);
				}
			}

			byte[]? pUserData = null;
			int nBytes = 0;
			if (buf.ReadOneBit() != 0) {
				if (IsUserDataFixedSize()) {
					nBytes = GetUserDataSize();
					Debug.Assert(nBytes > 0);
					pUserData = new byte[GetUserDataSizeBits()];
					buf.ReadBits(pUserData, GetUserDataSizeBits());
				}
				else {
					nBytes = (int)buf.ReadUBitLong(NetworkStringTableItem.MAX_USERDATA_BITS);
					if (nBytes > NetworkStringTableItem.MAX_USERDATA_SIZE) {
						Host.Error($"NetworkStringTableClient.ParseUpdate: message too large ({nBytes} bytes).");
						continue;
					}

					pUserData = new byte[nBytes];
					buf.ReadBytes(pUserData);
				}
			}

			if (entryIndex < GetNumStrings()) {
				if (pUserData != null) {
					SetStringUserData(entryIndex, nBytes, pUserData);
				}

				if (pEntry != null) {
					Assert(pEntry == GetString(entryIndex));
				}

				pEntry = new(GetString(entryIndex));
			}
			else {
				if (pEntry == null) {
					Msg($"NetworkStringTable.ParseUpdate: NULL pEntry, table {GetTableName()}, index {entryIndex}\n");
					pEntry = "";
				}

				AddString(true, pEntry, nBytes, pUserData);
			}

			if (history.Count > 31)
				history.RemoveAt(0);

			history.Add(pEntry ?? "");
		}
	}

	public void TriggerCallbacks(int tickAck) {
		if (ChangeFunc == null)
			return;

		Common.TimestampedLog($"Change({GetTableName()}):Start");

		int count = Items.Count();

		for (int i = 0; i < count; i++) {
			NetworkStringTableItem item = Items.Element(i);
			if (item.TickChanged <= tickAck)
				continue;

			byte[]? userData = item.GetUserData(out int userDataSize);
			ChangeFunc(CallbackObject, this, i, GetString(i), userData);
		}

		Common.TimestampedLog($"Change({GetTableName()}):End");
	}


	private static int CountSimilarCharacters(string str1, string str2) {
		int c = 0;
		int maxLen = Math.Min(str1.Length, str2.Length);
		int limit = (1 << SUBSTRING_BITS) - 1;
		while (c < maxLen && str1[c] == str2[c] && c < limit) {
			c++;
		}
		return c;
	}

	private static int GetBestPreviousString(List<string> history, string newstring, out int substringsize) {
		int bestindex = -1;
		int bestcount = 0;
		int c = history.Count;
		for (int i = 0; i < c; i++) {
			string prev = history[i];
			int similar = CountSimilarCharacters(prev, newstring);

			if (similar < 3)
				continue;

			if (similar > bestcount) {
				bestcount = similar;
				bestindex = i;
			}
		}

		substringsize = bestcount;
		return bestindex;
	}

	public int WriteUpdate(BaseClient? client, bf_write buf, int tickAck) {
		List<string> history = []; // StringHistoryEntry

		int entriesUpdated = 0;
		int lastEntry = -1;

		int count = Items.Count();

		for (int i = 0; i < count; i++) {
			NetworkStringTableItem p = Items.Element(i);

			// Client is up to date
			if (p.TickChanged <= tickAck)
				continue;

			// Write Entry index
			if ((lastEntry + 1) == i)
				buf.WriteOneBit(1);
			else {
				buf.WriteOneBit(0);
				buf.WriteUBitLong((uint)i, EntryBits);
			}

			// check if string can use older string as base eg "models/weapons/gun1" & "models/weapons/gun2"
			string pEntry = Items.String(i);

			if (p.TickCreated > tickAck) {
				// this item has just been created, send string itself
				buf.WriteOneBit(1);

				int bestprevious = GetBestPreviousString(history, pEntry, out int substringsize);
				if (bestprevious != -1) {
					buf.WriteOneBit(1);
					buf.WriteUBitLong((uint)bestprevious, 5); // history never has more than 32 entries
					buf.WriteUBitLong((uint)substringsize, SUBSTRING_BITS);
					buf.WriteString(pEntry.AsSpan(substringsize));
				}
				else {
					buf.WriteOneBit(0);
					buf.WriteString(pEntry);
				}
			}
			else
				buf.WriteOneBit(0);

			// Write the item's user data.
			byte[]? pUserData = p.GetUserData(out int len);
			if (pUserData != null && len > 0) {
				buf.WriteOneBit(1);

				if (IsUserDataFixedSize()) {
					// Don't have to send length, it was sent as part of the table definition
					buf.WriteBits(pUserData, GetUserDataSizeBits());
				}
				else {
					buf.WriteUBitLong((uint)len, NetworkStringTableItem.MAX_USERDATA_BITS);
					buf.WriteBits(pUserData, len * 8);
				}
			}
			else
				buf.WriteOneBit(0);

			// limit string history to 32 entries
			if (history.Count > 31)
				history.RemoveAt(0);

			// add string to string history
			history.Add(pEntry.Length > (1 << SUBSTRING_BITS) ? pEntry[..(1 << SUBSTRING_BITS)] : pEntry);

			entriesUpdated++;
			lastEntry = i;
		}

		return entriesUpdated;
	}

	public bool WriteBaselines(SVC_CreateStringTable msg, byte[] msg_buffer, nint msg_buffer_size) {
		msg.DataOut.StartWriting(msg_buffer, (int)msg_buffer_size, 0);

		msg.IsFilenames = IsFilenames;
		msg.TableName = TableName;
		msg.MaxEntries = GetMaxStrings();
		msg.NumEntries = GetNumStrings();
		msg.UserDataFixedSize = IsUserDataFixedSize();
		msg.UserDataSize = GetUserDataSize();
		msg.UserDataSizeBits = GetUserDataSizeBits();

		// tick = -1 ensures that all entries are updated = baseline
		int entries = WriteUpdate(null, msg.DataOut, -1);

		return entries == msg.NumEntries;
	}

	internal void UpdateMirrorTable(int tick_ack) {
		if (MirrorTable == null)
			return;

		MirrorTable.SetTick(TickCount); // use same tick

		bool bFullUpdate = tick_ack < LastFullChangedTick;
		if (bFullUpdate)
			MirrorTable.DeleteAllStrings();

		int count = Items.Count();

		for (int i = 0; i < count; i++) {
			NetworkStringTableItem p = Items.Element(i);

			// mirror is up to date
			if (!bFullUpdate && p.GetTickChanged() <= tick_ack && i < MirrorTable.GetNumStrings())
				continue;

			byte[]? userData = p.GetUserData(out int length);

			if (length == 0 || userData == null) {
				length = 0;
				userData = null;
			}

			// Check if we are updating an old entry or adding a new one
			if (i < MirrorTable.GetNumStrings())
				MirrorTable.SetStringUserData(i, length, userData);
			else {
				// Grow the table (entryindex must be the next empty slot)
				Assert(i == MirrorTable.GetNumStrings());
				ReadOnlySpan<char> name = Items.String(i);
				MirrorTable.AddString(true, name, length, userData);
			}
		}

		if (bFullUpdate) {
			FullUpdateFunc?.Invoke(this);

			FullUpdateCallback? mirrorUpdateFunc = MirrorTable.GetFullUpdateCallback();
			mirrorUpdateFunc?.Invoke(MirrorTable);
		}
	}

	public StringChangedDelegate? GetCallback() => ChangeFunc;
	public FullUpdateCallback? GetFullUpdateCallback() => FullUpdateFunc;

	public void SetFullUpdateCallback(FullUpdateCallback changeFunc) => FullUpdateFunc = changeFunc;
	public void DeleteAllStrings(bool reNetwork = false) {
		Items = null!;
		if (IsFilenames)
			Items = new NetworkStringFilenameDict();
		else
			Items = new NetworkStringDict();


		if (ItemsClientSide != null) {
			ItemsClientSide = null;
			ItemsClientSide = new NetworkStringDict();
			ItemsClientSide.Insert("___clientsideitemsplaceholder0___"); // 0 slot can't be used
			ItemsClientSide.Insert("___clientsideitemsplaceholder1___"); // -1 can't be used since it looks like the "invalid" index from other string lookups
		}

		if (reNetwork) {
			LastChangedTick = TickCount; // Mark as changed
			LastFullChangedTick = TickCount;
		}
	}
}

public class NetworkStringTableContainer : INetworkStringTableContainer
{
	private bool AllowCreation;
	private int TickCount;
	private bool Locked;
	private bool EnableRollback;
	private List<NetworkStringTable> Tables = new List<NetworkStringTable>();

	public INetworkStringTable? CreateStringTable(ReadOnlySpan<char> tableName, int maxEntries, int userDataFixedSize = 0, int userDataNetworkBits = 0) {
		return CreateStringTableEx(tableName, maxEntries, userDataFixedSize, userDataNetworkBits, false);
	}

	public INetworkStringTable? CreateStringTableEx(ReadOnlySpan<char> tableName, int maxEntries, int userDataFixedSize, int userDataNetworkBits, bool isFilenames) {
		if (!AllowCreation) {
			Host.Error($"Tried to create string table '{tableName}' at wrong time\n");
			return null;
		}

		NetworkStringTable? pTable = (NetworkStringTable?)FindTable(tableName);
		if (pTable != null) {
			Host.Error($"Tried to create string table '{tableName}' twice\n");
			return null;
		}

		if (Tables.Count >= INetworkStringTable.MAX_TABLES) {
			Host.Error($"Only {INetworkStringTable.MAX_TABLES} string tables allowed, can't create '{tableName}'");
			return null;
		}

		int id = Tables.Count;
		pTable = new NetworkStringTable(id, tableName, maxEntries, userDataFixedSize, userDataNetworkBits, isFilenames);

		if (EnableRollback) {
			pTable.EnableRollback();
		}

		pTable.SetTick(TickCount);

		Tables.Add(pTable);

		return pTable;
	}

	public void RemoveAllTables() {
		Tables.Clear();
	}

	public INetworkStringTable? FindTable(ReadOnlySpan<char> tableName) {
		foreach (NetworkStringTable pTable in Tables) {
			if (pTable.GetTableName().Equals(tableName, StringComparison.OrdinalIgnoreCase))
				return pTable;
		}

		return null;
	}

	public INetworkStringTable? GetTable(int tableId) {
		return Tables[tableId];
	}

	public int GetNumTables() {
		return Tables.Count;
	}

	public void SetTick(long tick) {
		Assert(tick >= 0);

		TickCount = (int)tick;

		for (int i = 0; i < Tables.Count; i++) {
			NetworkStringTable pTable = (NetworkStringTable)GetTable(i)!;

			Assert(pTable != null);

			pTable.SetTick(TickCount);
		}
	}

	public void SetAllowClientSideAddString(INetworkStringTable table, bool allowClientSideAddString) {
		foreach (NetworkStringTable pTable in Tables) {
			if (pTable == table) {
				pTable.SetAllowClientSideAddString(allowClientSideAddString);
				return;
			}
		}
	}

	public void Dump() {
		foreach (NetworkStringTable pTable in Tables) {
			pTable.Dump();
		}
	}
	public static readonly ConVar sv_dumpstringtables = new("sv_dumpstringtables", "0", FCvar.Cheat);
	public static readonly ConVar sv_compressstringtablebaselines_threshhold = new("sv_compressstringtablebaselines_threshold", "2048", 0, "Minimum size (in bytes) for stringtablebaseline buffer to be compressed.");


	public void WriteBaselines(bf_write buf) {
		SVC_CreateStringTable msg = new();

		nint msg_buffer_size = 2 * Protocol.MAX_PAYLOAD;
		byte[] msg_buffer = new byte[msg_buffer_size];

		for (int i = 0; i < Tables.Count; i++) {
			NetworkStringTable table = (NetworkStringTable)GetTable(i)!;

			int before = buf.BytesWritten;
			if (!table.WriteBaselines(msg, msg_buffer, msg_buffer_size))
				Host.Error($"Index error writing string table baseline {table.GetTableName()}\n");

			if (msg.DataOut.Overflowed)
				Warning($"Warning:  Overflowed writing uncompressed string table data for {table.GetTableName()}\n");

			msg.DataCompressed = false;
			if (msg.DataOut.BytesWritten >= sv_compressstringtablebaselines_threshhold.GetInt()) {

				// TERROR: bzip-compress the stringtable before adding it to the packet.  Yes, the whole packet will be bzip'd,
				// but the uncompressed data also has to be under the NET_MAX_PAYLOAD limit.
				int numBytes = msg.DataOut.BytesWritten;
				// Worst-case sized scratch buffer; BufferToBufferCompress_Snappy reslices it down to the actual compressed length.
				Span<byte> compressedData = new byte[Common.GetIdealDestinationCompressionBufferSize_LZSS((uint)numBytes)];

				// Only keep the compressed form if it's actually smaller; otherwise fall through and send uncompressed.
				if (Common.BufferToBufferCompress_LZSS(ref compressedData, msg.DataOut.GetData()![..numBytes]) && compressedData.Length < numBytes) {
					int compressedSize = compressedData.Length;
					msg.DataCompressed = true;
					msg.DataOut.Reset();
					msg.DataOut.WriteLong(numBytes);           // uncompressed size
					msg.DataOut.WriteLong(compressedSize);     // compressed size
					msg.DataOut.WriteBits(compressedData, compressedSize * 8);    // compressed data
				}
			}

			if (!msg.WriteToBuffer(buf))
				Host.Error($"Overflow error writing string table baseline {table.GetTableName()}\n");

			int after = buf.BytesWritten;
			if (sv_dumpstringtables.GetBool())
				DevMsg($"NetworkStringTableContainer.WriteBaselines wrote {after - before} bytes for table {table.GetTableName()} [space remaining {buf.BytesLeft} bytes]\n");
		}
	}

	public void SetAllowCreation(bool state) {
		AllowCreation = state;
	}

	public void WriteUpdateMessage(BaseClient? client, int tickAck, bf_write buf) {
		byte[] msg_buffer = new byte[Protocol.MAX_PAYLOAD];

		for (int i = 0; i < Tables.Count; i++) {
			NetworkStringTable table = (NetworkStringTable)GetTable(i)!;

			if (!table.ChangedSinceTick(tickAck))
				continue;

			SVC_UpdateStringTable msg = new() {
				TableID = table.GetTableId()
			};
			msg.DataOut.StartWriting(msg_buffer, Protocol.MAX_PAYLOAD, 0);
			msg.ChangedEntries = table.WriteUpdate(client, msg.DataOut, tickAck);

			if (msg.ChangedEntries <= 0)
				continue;

			if (!msg.WriteToBuffer(buf))
				Host.Error($"Overflow error writing string table update for {table.GetTableName()}\n");

			if (client != null && client.Tracing != 0)
				client.TraceNetworkMsg(0, $"Sent update for string table {table.GetTableName()} with {msg.ChangedEntries} changed entries\n");
		}
	}

	internal void DirectUpdate(int tick_ack) {
		for (int i = 0; i < Tables.Count; i++) {
			NetworkStringTable table = (NetworkStringTable)GetTable(i)!;

			Assert(table != null);

			if (!table.ChangedSinceTick(tick_ack))
				continue;

			table.UpdateMirrorTable(tick_ack);
		}
	}
}
