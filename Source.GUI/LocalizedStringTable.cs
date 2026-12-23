using CommunityToolkit.HighPerformance;

using Source.Common;
using Source.Common.Filesystem;
using Source.Common.Formats.Keyvalues;
using Source.Common.Launcher;

namespace Source.GUI;

public struct LocalizationFileInfo
{
	internal string SymName;
	internal string SymPathID;
	internal bool IncludeFallbacks;
}

public class LocalizedStringTable(ISystem system, IFileSystem fileSystem) : ILocalize
{
	bool UseOnlyLongestLanguageString;
	string? Language;

	public readonly List<LocalizationFileInfo> LocalizationFiles = [];
	ulong curSymbol;
	public readonly Dictionary<ulong, ulong> HashToSymbol = [];
	public readonly Dictionary<ulong, string> Lookup = [];

	public bool AddFile(ReadOnlySpan<char> file, ReadOnlySpan<char> pathID = default, bool includeFallbackSearchPaths = false) {
		const string LANGUAGE_STRING = "%language%";
		const string ENGLISH_STRING = "english";
		const int MAX_LANGUAGE_NAME_LENGTH = 64;

		Span<char> language = stackalloc char[MAX_LANGUAGE_NAME_LENGTH];
		Span<char> fileName = stackalloc char[MAX_PATH];

		int langptr = file.IndexOf(LANGUAGE_STRING);
		if (langptr != -1) {
			if (system.CommandLineParamExists("-all_languages")) {
				ReadOnlySpan<char> fileBase = file[..langptr];
				UseOnlyLongestLanguageString = true;
				return AddAllLanguageFiles(fileBase);
			}
			bool success;

			string fileName2 = new string(file).Replace(LANGUAGE_STRING, ENGLISH_STRING);
			success = AddFile(fileName2, pathID, includeFallbackSearchPaths);

			system.GetUILanguage(language);

			ReadOnlySpan<char> uiLanguage = language.SliceNullTerminatedString();
			if (!uiLanguage.IsEmpty && !uiLanguage.Equals(ENGLISH_STRING, StringComparison.OrdinalIgnoreCase)) {
				string fileName3 = new string(file).Replace(LANGUAGE_STRING, new(uiLanguage));
				success &= AddFile(fileName3, pathID, includeFallbackSearchPaths);
			}

			return success;
		}

		LocalizationFileInfo search;
		search.SymName = new string(file);
		search.SymPathID = !pathID.IsEmpty ? new string(pathID) : "";
		search.IncludeFallbacks = includeFallbackSearchPaths;

		Span<LocalizationFileInfo> localizationFiles = LocalizationFiles.AsSpan();
		int lfc = localizationFiles.Length;
		for (int lf = 0; lf < lfc; ++lf) {
			ref LocalizationFileInfo entry = ref localizationFiles[lf];
			if (entry.SymName.Hash() == file.Hash()) {
				LocalizationFiles.RemoveAt(lf);
				break;
			}
		}

		LocalizationFiles.Add(search);

		KeyValues kvs = new();
		kvs.UsesConditionals(true);
		kvs.UsesEscapeSequences(true);
		if (kvs.LoadFromFile(fileSystem, file, pathID)) {
			var tokens = kvs.FindKey("Tokens", true)!;
			foreach (var token in tokens) {
				if (token == null)
					continue;

				// Hash the incoming string.
				ReadOnlySpan<char> incomingName = token.Name;
				ulong nameHash = incomingName.Hash();
				// Check if we've produced a hash for this before.
				if (!HashToSymbol.TryGetValue(nameHash, out ulong symbol)) {
					// and if not, produce a new symbol
					symbol = HashToSymbol[nameHash] = ++curSymbol;
				}

				// Write this symbol
				Lookup[symbol] = new string(token.GetString());
			}
			return true;
		}
		else {
			AssertMsg(false, "Bad localization file?");
			return false;
		}

	}

	public bool AddString(ReadOnlySpan<char> tokenName, ReadOnlySpan<char> unicodeString, ReadOnlySpan<char> fileName) {
		if (tokenName.IsEmpty)
			return false;

		if (!Find(tokenName).IsEmpty)
			return false;

		ulong symbol = HashToSymbol[tokenName.Hash()] = ++curSymbol;
		Lookup[symbol] = new string(unicodeString);
		return true;
	}

	private bool AddAllLanguageFiles(ReadOnlySpan<char> fileBase) {
		throw new NotImplementedException();
	}

	public ulong FindIndex(ReadOnlySpan<char> value) {
		value = value.SliceNullTerminatedString();

		return HashToSymbol.TryGetValue(value.Hash(), out ulong index) ? index : INVALID_LOCALIZE_STRING_INDEX;
	}

	public const ulong INVALID_LOCALIZE_STRING_INDEX = ulong.MaxValue;

	public ReadOnlySpan<char> GetValueByIndex(ulong hash) {
		return Lookup.TryGetValue(hash, out string? value) ? value : null;
	}

	public ReadOnlySpan<char> Find(ReadOnlySpan<char> text) {
		text = text.SliceNullTerminatedString();

		if (text.Length > 0 && text[0] == '#')
			text = text[1..];
		ulong index = FindIndex(text);
		if (index == INVALID_LOCALIZE_STRING_INDEX)
			return null;
		return GetValueByIndex(index);
	}
	public ReadOnlySpan<char> TryFind(ReadOnlySpan<char> text) {
		text = text.SliceNullTerminatedString();

		if (text.Length > 0 && text[0] == '#')
			text = text[1..];
		ulong index = FindIndex(text);
		if (index == INVALID_LOCALIZE_STRING_INDEX)
			return text;
		return GetValueByIndex(index);
	}

	public void ConstructString(Span<char> localized, ReadOnlySpan<char> format, ReadOnlySpan<char> s1, ReadOnlySpan<char> s2, ReadOnlySpan<char> s3, ReadOnlySpan<char> s4, ReadOnlySpan<char> s5, ReadOnlySpan<char> s6, ReadOnlySpan<char> s7, ReadOnlySpan<char> s8) {
		if (localized.IsEmpty)
			return;

		format = format.SliceNullTerminatedString();

		int writePtr = 0;
		int readPtr = 0;

		while (readPtr < format.Length && writePtr < localized.Length - 1) {
			if (readPtr + 2 < format.Length && format[readPtr] == '%' && format[readPtr + 1] == 's') {
				ReadOnlySpan<char> param;
				switch (format[readPtr + 2]) {
					case '1': param = s1; break;
					case '2': param = s2; break;
					case '3': param = s3; break;
					case '4': param = s4; break;
					case '5': param = s5; break;
					case '6': param = s6; break;
					case '7': param = s7; break;
					case '8': param = s8; break;
					default:
						Warning("Bad format string in LocalizedStringTable.ConstructString\n");
						localized[writePtr] = '\0';
						return;
				}

				writePtr += param.SliceNullTerminatedString().ClampedCopyTo(localized[writePtr..^1]);
				readPtr += 3;
			}
			else
				localized[writePtr++] = format[readPtr++];
		}

		localized[writePtr] = '\0';
	}
}
