# libs

No third-party binaries are committed here. Copy these before building.

## From `<GameDir>/MelonLoader/net6/`
- MelonLoader.dll
- Il2CppInterop.Runtime.dll
- 0Harmony.dll

## From `<GameDir>/MelonLoader/Il2CppAssemblies/` (generated on first game launch)
- Il2CppGameAssembly.dll
- Il2Cppmscorlib.dll
- Il2CppSystem.dll
- Il2CppSystem.Core.dll
- Il2CppIC.UI.dll
- Il2CppIC.Utility.Runtime.dll
- UnityEngine.CoreModule.dll
- UnityEngine.UI.dll
- UnityEngine.UIModule.dll
- UnityEngine.TextRenderingModule.dll
- UnityEngine.IMGUIModule.dll
- UnityEngine.InputLegacyModule.dll
- UnityEngine.ImageConversionModule.dll

They are only required at compile time (`<Private>false</Private>`).
