
using Source.Common;
using Source.Common.Client;
using Source.Common.Commands;
using Source.Common.Server;
using Source.Engine.Client;

namespace Source.Engine;

public static class DtCommonEng
{

	public const int PROPINFOBITS_NUMPROPS = 10;
	public const int PROPINFOBITS_TYPE = 5;
	public const int PROPINFOBITS_FLAGS = DtCommon.SPROP_NUMFLAGBITS_NETWORKED;
	public const int PROPINFOBITS_STRINGBUFFERLEN = 10;
	public const int PROPINFOBITS_NUMBITS = 7;
	public const int PROPINFOBITS_RIGHTSHIFT = 6;
	public const int PROPINFOBITS_NUMELEMENTS = 10;


	public static readonly LinkedList<RecvTable> RecvTables = [];
	public static readonly LinkedList<RecvDecoder> RecvDecoders = [];
	public static readonly LinkedList<ClientSendTable> ClientSendTables = [];
	public static int PropsDecoded = 0;

	internal static void CreateClientTablesFromServerTables() {
		if (serverGameDLL == null)
			Sys.Error("DataTable_CreateClientTablesFromServerTables:  No serverGameDLL loaded!");

		ServerClass? classes = serverGameDLL!.GetAllServerClasses();
		ServerClass? cur;

		HashSet<SendTable> visited = [];

		for (cur = classes; cur != null; cur = cur.Next)
			MaybeCreateReceiveTable(visited, cur.Table, true);

		for (cur = classes; cur != null; cur = cur.Next)
			MaybeCreateReceiveTable_R(visited, cur.Table);
	}

	private static void MaybeCreateReceiveTable_R(HashSet<SendTable> visited, SendTable table) {
		MaybeCreateReceiveTable(visited, table, false);

		for (int i = 0; i < (table.Props?.Length ?? 0); i++) {
			SendProp prop = table.Props![i];
			if (prop.Type == SendPropType.DataTable)
				MaybeCreateReceiveTable_R(visited, prop.GetDataTable()!);
		}
	}

	private static void MaybeCreateReceiveTable(HashSet<SendTable> visited, SendTable table, bool needDecoder) {
		if (visited.Contains(table))
			return;

		visited.Add(table);

		SetupReceiveTableFromSendTable(table, needDecoder);
	}

	public static RecvTable? FindRecvTable(string? name) {
		return RecvTables.FirstOrDefault(x => x.GetName().Equals(name, StringComparison.OrdinalIgnoreCase));
	}

	public static bool SetupReceiveTableFromSendTable(SendTable sendTable, bool needsDecoder) {
		ClientSendTable clientSendTable = new ClientSendTable();
		SendTable table = clientSendTable.SendTable;
		ClientSendTables.AddLast(clientSendTable);

		table.NetTableName = sendTable.NetTableName;

		if (needsDecoder) {
			RecvDecoder decoder = new RecvDecoder();
			RecvDecoders.AddLast(decoder);

			RecvTable? recvTable = FindRecvTable(table.NetTableName);
			if (recvTable == null) {
				recvTable = FindRenamedTable(table.NetTableName);
				if (recvTable == null) {
					Warning($"No matching RecvTable for SendTable '{table.NetTableName}'.\n");
					return false;
				}
			}

			recvTable.Decoder = decoder;
			decoder.Table = recvTable;

			decoder.ClientSendTable = clientSendTable;
			decoder.Precalc.SendTable = clientSendTable.GetSendTable()!;
			clientSendTable.GetSendTable()!.Precalc = decoder.Precalc;

			recvTable.SetupArrayProps_R();
		}

		table.Props = (sendTable.Props != null) ? new SendProp[sendTable.Props.Length] : null;
		clientSendTable.Props.EnsureCount(table.Props?.Length ?? 0);

		for (int iProp = 0; iProp < (table.Props?.Length ?? 0); iProp++) {
			// Fill the same types
			table.Props![iProp] = new SendProp();
		}

		for (int iProp = 0; iProp < (table.Props?.Length ?? 0); iProp++) {
			ClientSendProp clientProp = clientSendTable.Props[iProp];
			SendProp prop = table!.Props![iProp];
			SendProp sendTableProp = sendTable!.Props![iProp];

			prop.Type = sendTableProp.Type;
			prop.FieldInfo = sendTableProp.FieldInfo;
			prop.NameOverride = sendTableProp.NameOverride;
			prop.SetFlags(sendTableProp.GetFlags());

			if (commandLine.FindParm("-dti") != 0 && !sendTableProp.GetParentArrayPropName().IsEmpty) {
				prop.ParentArrayPropName = new(sendTableProp.GetParentArrayPropName());
			}

			if (prop.Type == SendPropType.DataTable) {
				ReadOnlySpan<char> dtName = sendTableProp.ExcludeDTName;

				if (sendTableProp.GetDataTable() != null)
					dtName = sendTableProp.GetDataTable()!.NetTableName;

				Assert(!dtName.IsEmpty);

				clientProp.SetTableName(dtName);

				prop.SetDataTableProxyFn(sendTableProp.GetDataTableProxyFn());
				prop.SetOffset(sendTableProp.GetOffset());
			}
			else {
				if (prop.IsExcludeProp()) {
					prop.ExcludeDTName = new(sendTableProp.GetExcludeDTName());
				}
				else if (prop.GetPropType() == SendPropType.Array) {
					prop.SetNumElements(sendTableProp.GetNumElements());
				}
				else {
					prop.LowValue = sendTableProp.LowValue;
					prop.HighValue = sendTableProp.HighValue;
					prop.Bits = sendTableProp.Bits;
				}
			}
		}

		return true;
	}

	private static RecvTable? FindRenamedTable(string? oldTableName) {
		RenamedRecvTableInfo cur = g_ClientDLL!.GetRenamedRecvTableInfos();

		while (cur != null && (cur.OldName != null && cur.NewName != null)) {
			if (cur.OldName.Equals(oldTableName, StringComparison.OrdinalIgnoreCase))
				return FindRecvTable(cur.NewName);

			cur = cur.Next;
		}

		return null;
	}

	internal static void CreateClientClassInfosFromServerClasses(BaseClientState state) {
		ServerClass? classes = serverGameDLL.GetAllServerClasses();

		int nClasses = 0;
		for (ServerClass? cur = classes; cur != null; cur = cur.Next)
			nClasses++;

		state.ServerClasses = null;

		Assert(nClasses > 0);

		state.NumServerClasses = nClasses;
		state.ServerClasses = new C_ServerClassInfo[state.NumServerClasses];

		if (state.ServerClasses == null) {
			Host.EndGame(true, $"CL_ParseClassInfo: can't allocate {state.NumServerClasses} C_ServerClassInfos.\n");
			return;
		}

		int curID = 0;
		for (ServerClass? svclass = classes; svclass != null; svclass = svclass.Next) {
			Assert(svclass.ClassID >= 0 && svclass.ClassID < nClasses);

			svclass.ClassID = curID++;

			state.ServerClasses[svclass.ClassID] = new() {
				ClassName = svclass.NetworkName,
				DatatableName = new(svclass.Table.GetName())
			};
		}
	}

	internal static void ClearWriteFlags(ServerClass serverClasses) {
		throw new NotImplementedException();
	}
}
