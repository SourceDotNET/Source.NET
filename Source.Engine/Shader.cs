
using Source.Common.MaterialSystem;

namespace Source.Engine;

public static class Shader
{
	public static readonly MaterialProxyFactory s_MaterialProxyFactory = new();
	public static void SwapBuffers() {
		materials.SwapBuffers();
	}
}
