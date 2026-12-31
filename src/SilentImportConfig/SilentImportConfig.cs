using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Elements.Assets;

using FrooxEngine;

using HarmonyLib;

using ResoniteModLoader;

namespace SilentImportConfig
{
	public sealed class SilentImportConfig : ResoniteMod
	{
		internal const string NameConstant = nameof(SilentImportConfig);

		internal const string VersionConstant = "1.0.0";

		public override string Name => NameConstant;

		public override string Author => "Dominion";

		public override string Version => VersionConstant;

		public override string Link => $"https://github.com/Cyberboss/{NameConstant}";

		[AutoRegisterConfigKey]
		private static readonly ModConfigurationKey<bool> Enabled = new ModConfigurationKey<bool>("Enabled", "Mod Enabled", () => true);

		private static Dictionary<AssetClass, ModConfigurationKey<bool>>? ClassConfigs;


		public override void OnEngineInit()
		{
			GetConfiguration()!.Save(true);

			Debug("Running harmony patches");
			Harmony harmony = new($"net.dextraspace.{NameConstant}");
			harmony.PatchAll(Assembly.GetExecutingAssembly());
		}

		public override void DefineConfiguration(ModConfigurationDefinitionBuilder builder)
		{
			var configs = new Dictionary<AssetClass, ModConfigurationKey<bool>>();
			List<AssetClass> allClasses = [.. Enum.GetValues(typeof(AssetClass)).Cast<AssetClass>()];

			foreach (var assetClass in allClasses.OrderBy(unorderedAssetClass => unorderedAssetClass.ToString()))
			{
				var key = new ModConfigurationKey<bool>(
					assetClass.ToString(),
					$"Run imports of {nameof(AssetClass)}.{assetClass} silently (without a dialog).",
					() => true);
				configs.Add(assetClass, key);
				builder.Key(key);
			}

			ClassConfigs = configs;
		}

		[HarmonyPatch(typeof(ImageImportDialog), "OnAwake")]
		class ImageImportDialog_OnStart_Patch
		{
			public static bool Prefix(ImageImportDialog __instance)
			{
				if (!Enabled.Value)
				{
					Debug($"Mod disabled, not patching {nameof(ImageImportDialog)}.OnAwake");
					return true;
				}

				var classConfigs = ClassConfigs;
				if (classConfigs == null)
				{
					Error("Mod configuration definition was not initialized!");
					return true;
				}

				if (!classConfigs.TryGetValue(AssetClass.Texture, out var configKey))
				{
					Error($"No configuration key found for asset class: {AssetClass.Texture}!");
					return true;
				}

				if (!configKey.Value)
				{
					Msg($"Asset class not configured to force import silently: {AssetClass.Texture}");
					return true;
				}

				Msg($"Forcing clipboard import for asset class {AssetClass.Texture} to import silently");
				__instance.World.RunSynchronously(() =>
				{
					try
					{
						__instance.RunImport();
					}
					catch (Exception ex)
					{
						Error($"Forced clipboard import failed: {ex}");
					}
				});

				return true;
			}
		}

		[HarmonyPatch(typeof(UniversalImporter), "ImportTask")]
		class UniversalImport_ImportTask_Patch
		{
			public static void Prefix(object[] __args)
			{
				if (!Enabled.Value)
				{
					Debug($"Mod disabled, not patching {nameof(UniversalImporter)}.ImportTask");
					return;
				}

				if (__args.Length < 2)
				{
					Error("Expected at least two arguments in call to ImportTask!");
					return;
				}

				var firstArg = __args[0];
				if (firstArg is not AssetClass assetClass)
				{
					Error($"Last argument to ImportTask was not a bool! Expected the 'assetClass' enum! Got: {firstArg?.GetType().ToString() ?? "(NULL)"}");
					return;
				}

				var classConfigs = ClassConfigs;
				if (classConfigs == null)
				{
					Error("Mod configuration definition was not initialized!");
					return;
				}

				if (!classConfigs.TryGetValue(assetClass, out var configKey))
				{
					Error($"No configuration key found for asset class: {assetClass}!");
					return;
				}

				if (!configKey.Value)
				{
					Msg($"Asset class not configured to force import silently: {assetClass}");
					return;
				}

				var index = __args.Length - 1;
				var lastArg = __args[index];

				if (lastArg is not bool asBool)
				{
					Error($"Last argument to ImportTask was not a bool! Expected the 'silent' bool! Got: {lastArg?.GetType().ToString() ?? "(NULL)"}");
					return;
				}

				if (asBool)
				{
					Debug("Last argument to ImportTask was already true ('silent')");
					return;
				}

				Msg($"Forcing asset class {assetClass} to import silently");
				__args[index] = true;
			}
		}
	}
};
