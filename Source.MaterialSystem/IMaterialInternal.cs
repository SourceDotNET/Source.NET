using Source.Common.Formats.Keyvalues;
using Source.Common.MaterialSystem;

using System.Collections;
using System.Runtime.InteropServices;

namespace Source.MaterialSystem;

public struct MaterialLookup(IMaterialInternal? material, ulong symbol, bool manuallyCreated)
{
	public readonly ulong Hash() {
		Span<byte> ugh = stackalloc byte[9];
		Span<ulong> sym = [symbol]; MemoryMarshal.Cast<ulong, byte>(sym).CopyTo(ugh);
		ugh[8] = (byte)(manuallyCreated ? 1 : 0);
		return ugh.Hash();
	}

	public readonly IMaterialInternal? Material => material;
	public readonly ulong Symbol => symbol;
	public readonly bool ManuallyCreated => manuallyCreated;
}

public class MaterialDict(MaterialSystem materials) : IEnumerable<IMaterialInternal>
{
	readonly List<MaterialLookup> Materials = [];
	readonly Dictionary<ulong, int> Slots = [];
	readonly Stack<int> FreeSlots = [];

	public IMaterialInternal? FindMaterial(ReadOnlySpan<char> name, bool manuallyCreated) {
		MaterialLookup lookup = new(null, name.Hash(), manuallyCreated);
		if (Slots.TryGetValue(lookup.Hash(), out int slot))
			return Materials[slot].Material;
		return null;
	}

	public void AddMaterialToMaterialList(IMaterialInternal material) {
		MaterialLookup lookup = new(material, material.GetName().Hash(), material.IsManuallyCreated());
		ulong hash = lookup.Hash();
		if (Slots.TryGetValue(hash, out int slot)) {
			Materials[slot] = lookup;
			return;
		}

		if (FreeSlots.TryPop(out slot))
			Materials[slot] = lookup;
		else {
			slot = Materials.Count;
			Materials.Add(lookup);
		}
		Slots[hash] = slot;
	}

	public void RemoveMaterial(IMaterialInternal material) {
		MaterialLookup lookup = new(material, material.GetName().Hash(), material.IsManuallyCreated());
		if (Slots.Remove(lookup.Hash(), out int slot)) {
			Materials[slot] = default;
			FreeSlots.Push(slot);
		}
	}

	public IEnumerator<IMaterialInternal> GetEnumerator() {
		for (int i = 0; i < Materials.Count; i++) {
			IMaterialInternal? material = Materials[i].Material;
			if (material == null)
				continue;
			yield return material;
		}
	}

	IEnumerator IEnumerable.GetEnumerator() {
		return GetEnumerator();
	}

	HashSet<ulong> Missing = [];

	public bool NoteMissing(ReadOnlySpan<char> name) {
		return Missing.Add(name.Hash());
	}

	public IMaterialInternal AddMaterialSubRect(Span<char> matNameWithExtension, ReadOnlySpan<char> textureGroupName, KeyValues keyValues, KeyValues pPatchKeyValues) {
		IMaterialInternal material = materials.CreateMaterial(matNameWithExtension, textureGroupName, null);
		AddMaterialToMaterialList(material);
		Warning($"AddMaterialSubRect TODO!\n");
		return material;
	}

	internal IMaterialInternal AddMaterial(Span<char> name, ReadOnlySpan<char> textureGroupName) {
		IMaterialInternal material = materials.CreateMaterial(name, textureGroupName, null);
		AddMaterialToMaterialList(material);
		return material;
	}

	public IMaterial? GetMaterial(MaterialHandle_t idx) {
		lock (Mutex) {
			return Materials[(int)idx].Material;
		}
	}

	public IMaterialInternal? GetMaterialInternal(MaterialHandle_t idx) {
		lock (Mutex) {
			IMaterialInternal? material = Materials[(int)idx].Material;
			Assert(material == null || material.IsRealTimeVersion());
			return material;
		}
	}

	MaterialHandle_t NextFilledSlot(int start) {
		ReadOnlySpan<MaterialLookup> materials = CollectionsMarshal.AsSpan(Materials);
		for (int i = start; i < materials.Length; i++) {
			if (materials[i].Material != null)
				return i;
		}
		return InvalidMaterial();
	}

	public MaterialHandle_t FirstMaterial() {
		lock (Mutex) {
			return NextFilledSlot(0);
		}
	}
	public MaterialHandle_t NextMaterial(MaterialHandle_t h) {
		lock (Mutex) {
			return NextFilledSlot((int)h + 1);
		}
	}
	public int GetNumMaterials() {
		lock (Mutex) {
			return Slots.Count;
		}
	}
	public MaterialHandle_t InvalidMaterial() => -1;

	readonly Lock Mutex = new();
}
