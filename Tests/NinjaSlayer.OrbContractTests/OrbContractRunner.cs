using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text.Json;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Migrations;
using MegaCrit.Sts2.Core.Saves.Test;
using MegaCrit.Sts2.Core.TestSupport;
using MegaCrit.Sts2.Core.Unlocks;
using NinjaSlayer.Cards.Standard;
using NinjaSlayer.Code.Patches;
using NinjaSlayer.Orbs;
using NinjaSlayer.Powers;
using NinjaSlayer.Content;
using NinjaSlayer.Scripts;
using STS2RitsuLib;
using STS2RitsuLib.Interop;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Patching.Core;

namespace NinjaSlayer.OrbContractTests;

public partial class OrbContractRunner : Node
{
    private static IDisposable UseCardSelector(ICardSelector selector, bool localOnly = false) =>
#if NINJASLAYER_CHANNEL_STABLE
        CardSelectCmd.UseSelector(selector, localOnly);
#else
        localOnly ? RunManager.Instance.CardSelectorStack.UseLocalSelector(selector)
            : MegaCrit.Sts2.Core.CardSelection.CardSelectorStack.SetTestSelector(selector);
#endif

    private static int _evoked;
    private static bool _hasPresentationResources;
    private MegaCrit.Sts2.Core.Assets.AtlasResourceLoader? _catalogAtlasLoader;
    private static readonly BlockingPlayerChoiceContext Choice = new();
    private static bool ResolveSceneFixtureRoom(ref MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom? __result)
    {
        __result = _hurtRoom;
        return false;
    }

    public override async void _Ready()
    {
        GD.Print("Starting orb product contracts.");
        try
        {
            Task run = RunContracts();
            await run;
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }


    private async Task RunContracts()
    {
        try
        {
            Assembly product = typeof(ShurikenOrb).Assembly;
            // Install fixture getters before scene callbacks can inline their original bodies.
            var sceneFixtures = new Harmony("NinjaSlayer.OrbContracts.SceneFixtures");
            sceneFixtures.Patch(AccessTools.PropertyGetter(typeof(NinjaSlayerSettings), "FreeControlEnabled"),
                prefix: new HarmonyMethod(typeof(OrbContractRunner), nameof(FreeSetting)));
            sceneFixtures.Patch(AccessTools.PropertyGetter(typeof(MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom), "Instance"),
                prefix: new HarmonyMethod(typeof(OrbContractRunner), nameof(ResolveSceneFixtureRoom)));
            string? expected = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_EXPECTED_SOURCE_REVISION");
            Require(expected?.Length == 40 && Metadata(product, "NinjaSlayerSourceRevision") == expected,
                "Candidate source revision must match the requested full SHA.");
            Require(Metadata(product, "NinjaSlayerHostChannel") == Metadata(GetType().Assembly, "NinjaSlayerHostChannel"),
                "Product and contract host channels differ.");
            string productPath = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_PRODUCT_ASSEMBLY")
                ?? throw new InvalidOperationException("Specify the candidate DLL path.");
            byte[] productBytes = System.IO.File.ReadAllBytes(productPath);
            using (var pe = new PEReader(new MemoryStream(productBytes)))
            {
                MetadataReader metadata = pe.GetMetadataReader();
                Require(metadata.GetGuid(metadata.GetModuleDefinition().Mvid) == product.ManifestModule.ModuleVersionId,
                    "The loaded product is not the requested candidate DLL.");
            }
            Require(typeof(Player).Assembly.ManifestModule.ModuleVersionId.ToString() ==
                System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_HOST_MVID"), "Loaded host MVID differs from the requested host.");
            GD.Print($"Candidate {expected}: {productPath}; SHA256 {Convert.ToHexString(SHA256.HashData(productBytes))}; host MVID {typeof(Player).Assembly.ManifestModule.ModuleVersionId}");
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_MULTIPLAYER_GREETING_ONLY") != "1"
                && System.Environment.GetEnvironmentVariable("NINJASLAYER_MULTIPLAYER_EVASION_ONLY") != "1")
                await VerifyUploadTransport();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_UPLOADS") == "1")
            {
                GD.Print("NinjaSlayer upload product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            TestMode.IsOn = true;
            AccessTools.Property(typeof(ModManager), nameof(ModManager.State)).SetValue(null, ModManagerState.Initialized);
            var productMod = new Mod
            {
                path = "res://", manifest = new ModManifest { id = "NinjaSlayer" },
                state = ModLoadState.Loaded,
                assemblies = [product]
            };
            ((List<Mod>)AccessTools.Field(typeof(ModManager), "_mods").GetValue(null)!).Add(productMod);
            AssemblyInfo.Init();
            AssemblyInfo.ModMap![product] = productMod;
            AssemblyInfo.ModMap[GetType().Assembly] = new Mod { path = "res://", manifest = new ModManifest { id = "NinjaSlayer.OrbContracts" } };
            _ = MegaCrit.Sts2.Core.Saves.SaveManager.Instance;
            string hostPack = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_HOST_PACK")
                ?? throw new InvalidOperationException("Product gameplay contracts require the host resource pack for native selection prompts.");
            Require(ProjectSettings.LoadResourcePack(hostPack, replaceFiles: false), "Could not mount the host resource pack.");
#if NINJASLAYER_CHANNEL_PREVIEW
            MountExportedHostScriptPaths();
#endif
            string? catalogDestination = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_CATALOG_OUTPUT");
            if (catalogDestination is not null)
                MountCatalogHostLocalization(catalogDestination);
            string? productPack = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_PRODUCT_PACK");
            if (productPack is not null)
            {
                Require(ProjectSettings.LoadResourcePack(productPack, replaceFiles: true), "Could not mount the product resource pack.");
                _hasPresentationResources = true;
            }
            else
                GD.Print("NOT RUN: tooltip and native event presentation contracts (no product resource pack supplied).");
            if (_hasPresentationResources || catalogDestination is not null)
            {
                // Native .sprites/*.tres paths are virtual atlas resources. The
                // standalone test scene does not run the game's menu bootstrap.
                _catalogAtlasLoader = new MegaCrit.Sts2.Core.Assets.AtlasResourceLoader();
                ResourceLoader.AddResourceFormatLoader(_catalogAtlasLoader, atFront: true);
                MegaCrit.Sts2.Core.Assets.AtlasManager.LoadAllAtlases();
            }
            // Reproduce a mod patching AutoPlay before RitsuLib/NinjaSlayer install wrapper hooks.
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_EARLY_AUTOPLAY") == "1")
                PatchAutoplayBeforeFramework();
            NinjaSlayer.Tests.RitsuTestAssets.Configure();
            RitsuLibFramework.Initialize();
            using (RitsuLibFramework.BeginModDataRegistration("NinjaSlayer"))
            {
                NinjaSlayerRunData.Register("NinjaSlayer");
                AccessTools.Method(typeof(ShurikenOrb), "RegisterSavedData").Invoke(null, ["NinjaSlayer"]);
                AccessTools.Method(product.GetType("NinjaSlayer.Code.Nodes.NinjaSlayerFreeControl"), "RegisterSavedData")
                    .Invoke(null, ["NinjaSlayer"]);
                AccessTools.Method(typeof(StrongShuriken), "RegisterSavedData").Invoke(null, ["NinjaSlayer"]);
            }
            ModTypeDiscoveryHub.RegisterModAssembly("NinjaSlayer", product);
            var configureDeck = AccessTools.Method(typeof(Entry), "ConfigureStartingDeck")
                .MakeGenericMethod(typeof(NinjaSlayerCharacter))
                .CreateDelegate<Action<CharacterRegistrationEntry<NinjaSlayerCharacter>>>();
            RitsuLibFramework.CreateContentPack("NinjaSlayer")
                .Character(configureDeck)
                .Card<NinjaSlayerCardPool, NinjaSlayer.Cards.OneMindOneBody>()
                .Card<MegaCrit.Sts2.Core.Models.CardPools.EventCardPool, NinjaSlayer.Cards.ZazenDrink>()
                .Apply();
            RitsuLibFramework.RegisterArchaicToothTranscendenceMapping<StraightPunch, NinjaSlayer.Cards.CollapseFist>();
            // Run the framework's post-mod-load discovery without loading menu/localization assets.
            AccessTools.Method(typeof(RitsuLibFramework).Assembly.GetType("STS2RitsuLib.Interop.Patches.ModTypeDiscoveryPatch", true), "Prefix")
                .Invoke(null, null);
            ModelDb.Init();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_CATALOG_OUTPUT") is null)
            {
                ModelDb.Inject(typeof(EvokeObserver));
                ModelDb.Inject(typeof(GuardAttackObserver));
            }
            string? minionPath = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_MINION_DLL");
            Assembly? minion = minionPath is null ? null : System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(Creature).Assembly)!
                .LoadFromAssemblyPath(System.IO.Path.GetFullPath(minionPath));
            if (minion is not null)
            {
                var minionMod = new Mod { path = "res://", manifest = new ModManifest { id = "MinionLib", affectsGameplay = true }, state = ModLoadState.Loaded,
                    assemblies = [minion]
                };
                ((List<Mod>)AccessTools.Field(typeof(ModManager), "_mods").GetValue(null)!).Add(minionMod);
                AssemblyInfo.ModMap![minion] = minionMod;
                ModelDb.Inject(minion.GetType("MinionLib.Powers.MinionGuardianPower", true)!);
                if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_MINION_FIRST") == "1")
                    new Harmony("MinionLib").CreateClassProcessor(minion.GetType("MinionLib.Powers.Patches.MinionGuardianOwnerDamageSuppressPatch", true)!).Patch();
            }
            string? hextechPath = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_HEXTECH_DLL");
            Assembly? hextech = hextechPath is null ? null : System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(Creature).Assembly)!
                .LoadFromAssemblyPath(System.IO.Path.GetFullPath(hextechPath));
            if (hextech is not null)
            {
                ModelDb.Inject(hextech.GetType("HextechRunes.NearDeathFeastRune", true)!);
                ModelDb.Inject(hextech.GetType("HextechRunes.HextechMayhemModifier", true)!);
            }
            MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache.Init();

            if (catalogDestination is not null)
            {
                // Offline resource/formatting validation uses the production export path.
                ModelDb.InitIds();
                SaveManager.Instance.InitSettingsDataForTest();
                SaveManager.Instance.InitPrefsDataForTest();
                MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
                NinjaSlayer.SmokeDriver.WebsiteCatalogExporter.Export(catalogDestination, assemblyPath: productPath);
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }

            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_FINISHER_FORECAST") == "1")
            {
                await VerifyMultiHitFinisherForecast();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }

            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_FRIENDLY_HIVE_BASELINE") == "1")
            {
                await VerifyFriendlyHiveBaseline();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }



            var patcher = RitsuLibFramework.CreatePatcher("NinjaSlayer.OrbContracts", "Product");
            patcher.RegisterPatch<ShurikenOrbChannelPatch>();
            patcher.RegisterPatch<ShurikenOrbAddVisualPatch>();
            patcher.RegisterPatch<ShurikenOrbRemoveSlotPatch>();
            patcher.RegisterPatch<ShurikenOrbRemoveVisualPatch>();
            patcher.RegisterPatch<ShurikenOrbPreviewPatch>();
            patcher.RegisterPatch<ShurikenOrbLayoutPatch>();
            patcher.RegisterPatch<ShurikenMultiCastPreviewPatch>();
            patcher.RegisterPatch<NarakuLifeDamagePatch>();
            patcher.RegisterPatch<NarakuPlayerVisualsPatch>();
            patcher.RegisterPatch<NarakuPlayerAnimationPatch>();
            patcher.RegisterPatch<SawatariDuelRewardsPatch>();
            patcher.RegisterPatch<SawatariTurnEndPatch>();
            patcher.RegisterPatch<SawatariWinCheckPatch>();
            patcher.RegisterPatch<NinjaSlayerSwipePowerStealPatch>();
            patcher.RegisterPatch<KarateDamageWavePatch>();
            patcher.RegisterPatch<NinjaSlayerRunSavePatch>();
            foreach (string name in new[] { "CardPlayResolutionBeforePatch", "CardPlayResolutionAfterPatch", "CardResolutionCleanupPatch", "AttackEvasionDamagePatch", "FriendlyCompanionPersonalHivePatch" })
                typeof(ModPatcherExtensions).GetMethod("RegisterPatch")!
                    .MakeGenericMethod(product.GetType("NinjaSlayer.Code.Patches." + name, true)!).Invoke(null, [patcher]);
            Require(patcher.PatchAll(), "Orb patches failed to install.");
            MegaCrit.Sts2.Core.Context.LocalContext.NetId = 1;
            AccessTools.Property(typeof(RunManager), nameof(RunManager.NetService)).SetValue(
                RunManager.Instance, new MegaCrit.Sts2.Core.Multiplayer.NetSingleplayerGameService());
            SaveManager.Instance.InitSettingsDataForTest();
            SaveManager.Instance.InitPrefsDataForTest();
            MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_FLAME_AND_ZANSHIN") == "1")
            {
                await VerifyFlameFinisher();
                await VerifyFlamePose();
                await VerifyZanshin();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_SAWATARI_CONTROLLER") == "1")
            {
                await VerifySawatariController();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_DARK_STRIKE_CONTACT") == "1")
            {
                await VerifyDarkStrikeContact();
                await VerifyDarkStrikeTheft();
                await VerifyTurningPointCardTypes();
                await VerifyRelease113Cards();
                VerifyNativeCompanionLayout();
#if NINJASLAYER_CHANNEL_PREVIEW
                await VerifyCompanionSelectionAndWuppy();
#endif
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_FEEDBACK_20261110") == "1")
            {
                await VerifyNovemberFeedback();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_NARAKU_IMAGE") != null)
            {
                await VerifyNarakuPanels();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_PRESENTATION_20261030") == "1")
            {
                await VerifyArchitectExitBounds();
                await VerifyNarakuPanels();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_FEEDBACK_20261021") is { } october21)
            {
                await VerifyOctober21Feedback(october21);
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_FEEDBACK_20261014") is { } feedbackMode)
            {
                if (feedbackMode != "tornado") await VerifyOctoberFeedbackCardsAndEvents();
                await VerifyAimPose();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            await VerifyFriendlyHive();
            await VerifyRelease113Cards();
            await VerifyNarakuPanels();
            await VerifyNarakuOtherCharacterVisuals();
            await VerifyArchitectExitBounds();
            if (minion is not null)
            {
                await VerifyMinionDamage(minion);
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            string? loadoutPath = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_LOADOUT_DLL");
            if (loadoutPath is not null)
            {
                Assembly loadout = System.Runtime.Loader.AssemblyLoadContext.GetLoadContext(typeof(Creature).Assembly)!
                    .LoadFromAssemblyPath(System.IO.Path.GetFullPath(loadoutPath));
                await VerifyLoadoutDamage(loadout);
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (hextech is not null)
            {
                await VerifyHextechDamage(hextech);
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            var presentation = new Harmony("NinjaSlayer.OrbContracts.Presentation");
            presentation.Patch(AccessTools.Method(product.GetType("NinjaSlayer.Cards.ShurikenCombat", true), "PlayStockThrowAnimation"),
                prefix: new HarmonyMethod(GetType(), nameof(SkipThrowAnimation)));
            string? networkRole = System.Environment.GetEnvironmentVariable("NINJASLAYER_MULTIPLAYER_ROLE");
            if (networkRole is not null)
            {
                await VerifyMultiplayer(networkRole);
                GD.Print("NinjaSlayer multiplayer product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_ORB_SLOTS") == "1")
            {
                SaveManager.Instance.InitSettingsDataForTest();
                SaveManager.Instance.InitPrefsDataForTest();
                MegaCrit.Sts2.Core.Localization.LocManager.Initialize();
                await VerifyLifecycle();
                await VerifyOrbSlotSemantics();
                await VerifyDiscards();
                await VerifyMultipleEvoke();
                await VerifyShuffleAndReplacement();
                await VerifyVolleyAndSave();
                await VerifyRunSaves();
                await VerifyCurrentCardInteractions();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_V024") == "1")
            {
                await VerifyV024();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_GUARD") == "1")
            {
                await VerifyV17();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_GAMEPLAY") == "1")
            {
                VerifyCardMetadata();
                await VerifyDarkStrikeTheft();
                await VerifyCurrentCardInteractions();
                await VerifyStrikeSynergy();
                await VerifyV020();
                await VerifyV17();
                await VerifyV023();
                await VerifyV024();
                await VerifyHissAndHuff();
                await VerifyHammerReplayPacing();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_TELEMETRY") == "1")
            {
                VerifyTelemetryConsent();
                await VerifyBalanceTelemetry();
                await VerifyReplayJournal();
                GD.Print("NinjaSlayer telemetry product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            await VerifyFeedbackV120();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_FEEDBACK_V120") is "1" or "orb" or "motion" or "sandpit")
            {
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            await VerifyCombatRegression();
            await VerifyRangedSources();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_FINISHERS") == "1"
                || System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_ATTACK_RECOVERY") == "1")
            {
                await VerifyAttackCadence();
                await VerifyAimPose();
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            await VerifyRelease038();
            await VerifyIaiLifeBoundary();
            await VerifySawatariWeapons();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_SAWATARI") == "1")
            {
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            if (_hasPresentationResources) await VerifyDarkStrikeContact();
#if NINJASLAYER_CHANNEL_PREVIEW
            await VerifyCompanionSelectionAndWuppy();
#endif
            await VerifyDarkStrikeTheft();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_DARK_STRIKE") == "1")
            {
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            await VerifyFreeControl();
            if (System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_ONLY_FREE_CONTROL") == "1")
            {
                GD.Print("NinjaSlayer orb product contracts passed.");
                GetTree().Quit(0);
                return;
            }
            await VerifyLifecycle();
            await VerifyOrbSlotSemantics();
            await VerifyDiscards();
            await VerifyMultipleEvoke();
            await VerifyShuffleAndReplacement();
            await VerifyVolleyAndSave();
            await VerifyRunSaves();
            await VerifyAttackCadence();
            await VerifyAimPose();
            await VerifyEntangledSpinExposure();
            await VerifyGroundShadows();
            VerifyCardMetadata();
            await VerifyCurrentCardInteractions();
            await VerifyStrikeSynergy();
            await VerifyV020();
            await VerifyV17();
            await VerifyV023();
            await VerifyV024();
            await VerifyMaintenanceRefactor();
            await VerifyHammerReplayPacing();
            VerifyTelemetryConsent();
            await VerifyBalanceTelemetry();
            await VerifyReplayJournal();
            string? successMarker = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_SUCCESS_MARKER");
            if (!string.IsNullOrWhiteSpace(successMarker))
                System.IO.File.WriteAllText(successMarker, "passed\n");
            GD.Print("NinjaSlayer orb product contracts passed.");
            GetTree().Quit(0);
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

#if NINJASLAYER_CHANNEL_PREVIEW
    private static void MountExportedHostScriptPaths()
    {
        // 0.115.0 omits the editor's C# source placeholders from its PCK.
        // The Mono editor still needs those paths to load the scripts already
        // compiled into sts2.dll when the test project mounts the host pack.
        string prefix = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"ninja-host-scripts-{System.Environment.ProcessId}");
        string placeholder = prefix + ".cs";
        string packPath = prefix + ".pck";
        System.IO.File.WriteAllText(placeholder, "// The script is provided by the host assembly.\n");
        using var pack = new PckPacker();
        Require(pack.PckStart(packPath) == Error.Ok, "Could not create the host script paths overlay.");
        int added = 0;
        foreach (string path in typeof(Creature).Assembly.GetTypes()
                     .SelectMany(type => type.GetCustomAttributesData())
                     .Where(attribute => attribute.AttributeType.FullName == "Godot.ScriptPathAttribute")
                     .Select(attribute => (string)attribute.ConstructorArguments[0].Value!)
                     .Distinct(StringComparer.Ordinal))
        {
            if (Godot.FileAccess.FileExists(path)) continue;
            Require(pack.AddFile(path, placeholder) == Error.Ok, $"Could not add the compiled host script path {path}.");
            added++;
        }
        Require(pack.Flush() == Error.Ok, "Could not finish the host script paths overlay.");
        System.IO.File.Delete(placeholder);
        if (added > 0)
            Require(ProjectSettings.LoadResourcePack(packPath, replaceFiles: false), "Could not mount the host script paths overlay.");
    }
#endif

    private static void MountCatalogHostLocalization(string destination)
    {
        string source = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_HOST_LOCALIZATION")
            ?? throw new InvalidOperationException("Offline catalog validation requires exact-version native localization.");
        Directory.CreateDirectory(destination);
        string packPath = Path.Combine(destination, "host-localization.pck");
        int files = 0;
        using (var pack = new PckPacker())
        {
            Require(pack.PckStart(packPath) == Error.Ok, "Could not create native localization overlay.");
            foreach (string language in MegaCrit.Sts2.Core.Localization.LocManager.Languages)
            {
                string directory = Path.Combine(source, language);
                Require(Directory.Exists(directory), $"Missing native localization directory: {directory}");
                string[] tables = Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal).ToArray();
                Require(tables.Length > 0, $"No native localization tables: {directory}");
                foreach (string table in tables)
                {
                    Require(pack.AddFile($"res://localization/{language}/{Path.GetFileName(table)}", table) == Error.Ok,
                        $"Could not pack native localization: {table}");
                    files++;
                }
            }
            Require(pack.Flush() == Error.Ok, "Could not finish native localization overlay.");
        }
        Require(ProjectSettings.LoadResourcePack(packPath, replaceFiles: true), "Could not mount exact-version native localization overlay.");
        GD.Print($"Native localization overlay: {source}; {files} tables; SHA256 {Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(packPath)))}");
        GD.Print("Offline formatting proof only: native host DLL and exact-version text; complete stable art/client NOT RUN.");
    }

    private static async Task VerifyRunSaves()
    {
        CardModel[] catalog = ModelDb.CardPool<NinjaSlayerCardPool>().AllCards.Concat(new CardModel[]
        {
            ModelDb.Card<Chado>(), ModelDb.Card<StraightKi>(),
            ModelDb.Card<BlackFlame>(), ModelDb.Card<StrongShuriken>(),
            ModelDb.Card<NinjaSlayer.Cards.BusyLine>(), ModelDb.Card<NinjaSlayer.Cards.Machete>(),
            ModelDb.Card<NinjaSlayer.Cards.ZazenDrink>()
        }).Distinct().ToArray();
        Require(catalog.Length == 93 && ModelDb.AllCharacters.Count(character => character is INinjaSlayerCharacter) == 1,
            "Current content must have 93 cards and one Ninja Slayer character.");
        CardModel[] rewards = ModelDb.CardPool<NinjaSlayerCardPool>()
            .GetUnlockedCards(UnlockState.all, CardMultiplayerConstraint.SingleplayerOnly).ToArray();
        foreach (var (rarity, expected) in new[]
        {
            (CardRarity.Common, NinjaSlayerCardRules.CommonRewardCardIds),
            (CardRarity.Uncommon, NinjaSlayerCardRules.UncommonRewardCardIds),
            (CardRarity.Rare, NinjaSlayerCardRules.RareRewardCardIds)
        })
            Require(rewards.Where(card => card.Rarity == rarity).Select(card => card.GetType().Name).SequenceEqual(expected),
                $"Unlocked {rarity} reward order differs from the approved board.");
        Player player = Player.CreateForNewRun<NinjaSlayerCharacter>(UnlockState.all, 1);
        player.InitializeSeed("save-contract");
        Require(player.Deck.Cards.Count == 10
            && player.Deck.Cards.Count(card => card is StrikeNinjaSlayer) == 4
            && player.Deck.Cards.Count(card => card is DefendNinjaSlayer) == 4
            && player.Deck.Cards.Count(card => card is StraightPunch) == 1
            && player.Deck.Cards.Count(card => card is ReadAhead) == 1, "New run must use the 4/4/1/1 starting deck.");
        var store = new MockGodotFileIo("user://orb-contract-saves");
        var saves = new RunSaveManager(1, store, new MigrationManager(store), forceSynchronous: true);
        var run = new SerializableRun { SchemaVersion = saves.SchemaVersion, Players = [player.ToSerializable()] };
        await saves.SaveRun(run, false);
        var loaded = saves.LoadRunSave();
        Require(loaded.Success, "New run save could not be read.");
        Player restored = Player.FromSerializable(loaded.SaveData!.Players.Single());
        Require(restored.Character is NinjaSlayerCharacter
            && restored.Deck.Cards.Select(card => card.Id).SequenceEqual(player.Deck.Cards.Select(card => card.Id))
            && restored.Relics.Select(relic => relic.Id).SequenceEqual(player.Relics.Select(relic => relic.Id)),
            "New run reload changed character, deck or relics.");

        // Synthetic removed-model inputs test failure preservation, not historical-save compatibility.
        Action<SerializablePlayer>[] removedModels =
        [
            save => save.CharacterId = new ModelId("CHARACTER", "NINJA_SLAYER_CHARACTER_NINJA_SLAYER_REDESIGN_CHARACTER"),
            save => save.Relics[0].Id = new ModelId("RELIC", "NINJA_SLAYER_RELIC_REDESIGN_V1_CHADO_BREATHING_RELIC"),
            save => save.Relics[0].Id = new ModelId("RELIC", "NINJA_SLAYER_RELIC_REDESIGN_V1_DEEP_CHADO_BREATHING_RELIC")
        ];
        foreach (Action<SerializablePlayer> remove in removedModels)
        {
            run.Players = [player.ToSerializable()];
            remove(run.Players[0]);
            await saves.SaveRun(run, false);
            string path = RunSaveManager.GetRunSavePath(1, RunSaveManager.runSaveFileName);
            string original = store.ReadFile(path) ?? throw new InvalidOperationException("Run fixture was not written.");
            store.Calls.Clear();
            loaded = saves.LoadRunSave();
            Require(loaded.Success, "An unknown model ID must remain readable as serialized data.");
            bool rejected = false;
            try { Player.FromSerializable(loaded.SaveData!.Players.Single()); }
            catch (MegaCrit.Sts2.Core.Models.Exceptions.ModelNotFoundException) { rejected = true; }
            Require(rejected, "A removed model must not silently load as a replacement model.");
            Require(store.ReadFile(path) == original && store.Calls.All(call => call.Method is not
                (MockGodotFileIo.Methods.writeFile or MockGodotFileIo.Methods.writeFileAsync
                or MockGodotFileIo.Methods.deleteFile or MockGodotFileIo.Methods.renameFile)),
                "Unsupported run loading must preserve the original file without writes or deletion.");
        }
        GD.Print("PASS new character inventory save/reload and removed-model file preservation");
    }

    private static async Task VerifyLifecycle()
    {
        using var combat = new OrbCombat(ninjaSlayer: true);
        await AddStock(combat.Player, 1);
        Require(combat.Stock == 1 && combat.Capacity == 0, "Dedicated Shuriken must not allocate a normal slot.");
        await OrbCmd.AddSlots(combat.Player, 1);
        await OrbCmd.Channel<LightningOrb>(Choice, combat.Player);
        await OrbCmd.EvokeNext(Choice, combat.Player);
        Require(combat.Stock == 1 && combat.Capacity == 1 && combat.Queue.Orbs.Single() is ShurikenOrb,
            "Native front evocation must prioritize a normal orb.");
        await OrbCmd.EvokeNext(Choice, combat.Player);
        Require(combat.Stock == 0 && combat.Capacity == 1 && combat.Queue.Orbs.Count == 0,
            "Dedicated depletion must leave normal capacity unchanged.");
        GD.Print("PASS dedicated stock, normal-orb priority and capacity preservation");
    }

    private static async Task VerifyDiscards()
    {
        foreach (int stock in new[] { 0, 1, 4 })
        {
            using var combat = new OrbCombat();
            await AddStock(combat.Player, stock);
            await PowerCmd.Apply<WatchfulBladesPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            int hp = combat.Enemy.CurrentHp;
            await CardCmd.Discard(Choice, new[] { combat.Card(), combat.Card(), combat.Card() });
            Require(combat.Stock == Math.Max(stock - 3, 0), $"Discard must consume existing stock at initial {stock}.");
            Require(hp - combat.Enemy.CurrentHp == Math.Min(stock, 3) * 6, "Recycled Blades must not replenish stock on discard.");
        }
        using (var combat = new OrbCombat())
        {
            await AddStock(combat.Player, 2);
            int before = _evoked;
            await CardCmd.Discard(Choice, combat.Card());
            Require(_evoked == before + 1, "Discard firing must dispatch the host AfterOrbEvoked hook.");
        }
        GD.Print("PASS discard sequence and recycling at zero, one and several stock");
    }

    private static async Task VerifyMultipleEvoke()
    {
        foreach (int shots in new[] { 2, 4 })
        {
            using var combat = new OrbCombat();
            await PowerCmd.Apply<StarlessNightPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            for (int chain = 0; chain < 2; chain++)
            {
                await AddStock(combat.Player, 3);
                int hp = combat.Enemy.CurrentHp;
                int before = _evoked;
                for (int i = 0; i < shots; i++)
                    await OrbCmd.EvokeNext(Choice, combat.Player, dequeue: i == shots - 1);
                Require(hp - combat.Enemy.CurrentHp == shots * 3 * 6, "Every native evoke must fire the entire stock.");
                Require(_evoked == before + shots, "Native evokes must emit one host event per invocation, not per projectile.");
                Require(combat.Stock == 0, "Multi-evoke must remove the orb after its last repetition.");
                Require(combat.Tokens == chain + 1, "Each stock gain generates one token regardless of subsequent evoke count.");
            }
        }
        GD.Print("PASS double and quadruple evokes and independent token chains");
    }

    private static async Task VerifyShuffleAndReplacement()
    {
        using (var combat = new OrbCombat())
        {
            await AddStock(combat.Player, 3);
            await PowerCmd.Apply<BladeCyclePower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            await PowerCmd.Apply<StarlessNightPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
            Creature second = combat.AddEnemy();
            int hp = combat.Enemy.CurrentHp;
            int before = _evoked;
            await Hook.AfterShuffle(combat.State, Choice, combat.Player);
            Require(2 * hp - combat.Enemy.CurrentHp - second.CurrentHp == 18 && combat.Stock == 2 && combat.Tokens == 0,
                "Upgraded shuffle fires all stock and consumes one without generating tokens.");
            Require(_evoked == before + 3, "Shuffle shots must dispatch the host evoke hook.");
        }
        using (var combat = new OrbCombat())
        {
            await AddStock(combat.Player, 3);
            int hp = combat.Enemy.CurrentHp;
            await OrbCmd.Channel<LightningOrb>(Choice, combat.Player);
            Require(hp - combat.Enemy.CurrentHp == 18, "Replacement must fire the pre-replacement stock.");
            Require(combat.Capacity == 1 && combat.Queue.Orbs.Single() is LightningOrb,
                "Other characters must preserve their normal slot when replacing Shuriken.");
        }
        GD.Print("PASS shuffle and full-slot replacement");
    }

    private static async Task VerifyVolleyAndSave()
    {
        using var combat = new OrbCombat();
        await AddStock(combat.Player, 3);
        ShurikenOrb orb = combat.Orb!;
        SavedProperties saved = SavedProperties.From(orb)!;
        var jsonOptions = new JsonSerializerOptions { IncludeFields = true };
        string json = JsonSerializer.Serialize(saved, jsonOptions);
        var restored = (ShurikenOrb)ModelDb.Orb<ShurikenOrb>().ToMutable();
        JsonSerializer.Deserialize<SavedProperties>(json, jsonOptions)!.Fill(restored);
        Require(restored.StackCount == 3, "Orb model data must round-trip stock without a second slot-capacity owner.");

        await PowerCmd.Apply<StarlessNightPower>(Choice, combat.Player.Creature, 1, combat.Player.Creature, null);
        int hp = combat.Enemy.CurrentHp;
        await (Task)AccessTools.Method(typeof(ShurikenOrb), "FireConsumedVolley").Invoke(orb, [Choice, 1, null])!;
        Require(hp - combat.Enemy.CurrentHp == 18 && combat.Stock == 0 && combat.Capacity == 1 && combat.Tokens == 0,
            "Hell Tornado consumes stock and preserves ordinary slots without generating tokens.");
        await AddStock(combat.Player, 3);
        await PowerCmd.Remove<StarlessNightPower>(combat.Player.Creature);
        combat.Enemy.SetCurrentHpInternal(1);
        await (Task)AccessTools.Method(typeof(ShurikenOrb), "FireConsumedVolley").Invoke(combat.Orb, [Choice, 1, null])!;
        Require(combat.Enemy.CurrentHp == 0 && combat.Stock == 0, "Lethal volley must stop and remove the empty orb.");
        combat.Player.AfterCombatEnd();
        combat.Player.ResetCombatState();
        Require(combat.Capacity == 0 && combat.Queue.Orbs.Count == 0, "The next combat must start without temporary orb state.");
        GD.Print("PASS saved model data, Hell Tornado volley and last-enemy cleanup");
    }

    private static Task AddStock(Player player, int amount) =>
        (Task)AccessTools.Method(typeof(ShurikenOrb), "AddStock").Invoke(null, [Choice, player, amount])!;

    private static void VerifyCardMetadata()
    {
        CardModel[] catalog = ModelDb.CardPool<NinjaSlayerCardPool>().AllCards.Concat(new CardModel[]
        {
            ModelDb.Card<Chado>(), ModelDb.Card<StraightKi>(),
            ModelDb.Card<BlackFlame>(), ModelDb.Card<StrongShuriken>(),
            ModelDb.Card<NinjaSlayer.Cards.BusyLine>(), ModelDb.Card<NinjaSlayer.Cards.Machete>(),
            ModelDb.Card<NinjaSlayer.Cards.ZazenDrink>()
        }).Distinct().OrderBy(card => card.Id.ToString(), StringComparer.Ordinal).ToArray();
        var states = catalog.SelectMany(canonical => (canonical.MaxUpgradeLevel == 0 ? new[] { false } : new[] { false, true }).Select(upgraded =>
        {
            CardModel card = canonical.ToMutable();
            if (upgraded) card.UpgradeInternal();
            return new
            {
                Id = card.Id.ToString(), Upgraded = upgraded,
                Cost = card.EnergyCost.GetWithModifiers(CostModifiers.Local),
                X = card.EnergyCost.CostsX, Type = card.Type.ToString(), Rarity = card.Rarity.ToString(),
                Target = card.TargetType.ToString(), card.CanBeGeneratedInCombat, card.CanBeGeneratedByModifiers,
                Keywords = card.Keywords.Select(value => value.ToString()).Order(StringComparer.Ordinal).ToArray(),
                Tags = card.Tags.Select(value => value.ToString()).Order(StringComparer.Ordinal).ToArray(),
                Portrait = ((ModCardTemplate)card).AssetProfile.PortraitPath,
                Vars = card.DynamicVars.Keys.Order(StringComparer.Ordinal).ToDictionary(key => key, key => card.DynamicVars[key].BaseValue)
            };
        })).ToArray();
        string actual = JsonSerializer.Serialize(states, new JsonSerializerOptions { WriteIndented = true });
        string? snapshot = System.Environment.GetEnvironmentVariable("NINJASLAYER_CONTRACT_CARD_SNAPSHOT");
        if (snapshot is not null)
        {
            System.IO.File.WriteAllText(snapshot, actual);
            GD.Print($"Card metadata snapshot: {snapshot}");
        }
        else
        {
            string expected = System.IO.File.ReadAllText(ProjectSettings.GlobalizePath("res://card-metadata.json"));
            JsonElement[] orderedExpected = JsonSerializer.Deserialize<JsonElement[]>(expected)!
                .OrderBy(item => item.GetProperty("Id").GetString(), StringComparer.Ordinal)
                .ThenBy(item => item.GetProperty("Upgraded").GetBoolean()).ToArray();
            Require(System.Text.Json.Nodes.JsonNode.DeepEquals(
                JsonSerializer.SerializeToNode(orderedExpected), System.Text.Json.Nodes.JsonNode.Parse(actual)),
                "Current card metadata differs from the approved baseline.");
            GD.Print("PASS 93 cards: IDs, costs, types, rarity, targets, generation, keywords, tags, art and base/upgraded values");
        }
    }

    private static bool SkipThrowAnimation(Action beforeThrow, ref Task __result)
    {
        beforeThrow();
        __result = Task.CompletedTask;
        return false;
    }

    private static string Metadata(Assembly assembly, string key) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(value => value.Key == key).Value!;
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public sealed class EvokeObserver : PowerModel
    {
        public int Discarded { get; private set; }
        public bool DrawOnDiscard { get; set; }
        public override async Task AfterCardDiscarded(PlayerChoiceContext choiceContext, CardModel card)
        {
            if (card.Owner != Owner.Player) return;
            Discarded++;
            if (DrawOnDiscard) await CardPileCmd.Draw(choiceContext, 1, card.Owner);
        }
        public CardModel? NestedFlameAttack { get; set; }
        public Func<Task>? AfterFlameDamage { get; set; }
        public override Task AfterDamageReceived(PlayerChoiceContext choiceContext, Creature target, DamageResult result,
            MegaCrit.Sts2.Core.ValueProps.ValueProp props, Creature? dealer, CardModel? cardSource)
        {
            if (cardSource is BlackFlame && AfterFlameDamage is { } callback)
            {
                AfterFlameDamage = null;
                return callback();
            }
            if (cardSource is BlackFlame && NestedFlameAttack is { } attack)
            {
                NestedFlameAttack = null;
                return CardCmd.AutoPlay(choiceContext, attack, target);
            }
            return Task.CompletedTask;
        }
        public int Deaths { get; private set; }
        public decimal Healing { get; private set; }
        public override PowerType Type => PowerType.Buff;
        public override PowerStackType StackType => PowerStackType.Single;
        public override Task AfterOrbEvoked(PlayerChoiceContext choiceContext, OrbModel orb, IEnumerable<Creature> targets)
        {
            _evoked++;
            if (orb is ShurikenOrb && AfterStockShot is { } callback)
            {
                AfterStockShot = null;
                return callback();
            }
            return Task.CompletedTask;
        }
        public Func<Task>? AfterStockShot { get; set; }
        public override Task AfterCurrentHpChanged(Creature creature, decimal delta)
        {
            if (creature == Owner && delta > 0) Healing += delta;
            return Task.CompletedTask;
        }
        public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature creature,
#if NINJASLAYER_CHANNEL_PREVIEW
            CardModel? source,
#endif
            bool wasRemovalPrevented, float deathAnimLength)
        {
            if (creature == Owner && !wasRemovalPrevented) Deaths++;
            return Task.CompletedTask;
        }
    }

    private sealed class OrbCombat : IDisposable, IPlayerCollection
    {
        public CombatState State { get; } = new();
        public IReadOnlyList<Player> Players => State.Players;
        public int GetPlayerSlotIndex(Player player) => Players.ToList().IndexOf(player);
        public Player? GetPlayer(ulong netId) => Players.FirstOrDefault(player => player.NetId == netId);
#if NINJASLAYER_CHANNEL_PREVIEW
        private readonly MegaCrit.Sts2.Core.CardSelection.CardSelectorStack? _previousSelectors;
#endif
        public Player Player { get; }
        public Creature Enemy { get; }
        public MegaCrit.Sts2.Core.Entities.Orbs.OrbQueue Queue => Player.PlayerCombatState!.OrbQueue;
        public ShurikenOrb? Orb => Queue.Orbs.OfType<ShurikenOrb>().SingleOrDefault();
        public int Stock => Orb?.StackCount ?? 0;
        public int Capacity => Queue.Capacity;
        public int Tokens => Player.Piles.SelectMany(pile => pile.Cards).Count(card => card is StrongShuriken);

        public OrbCombat(bool ninjaSlayer = false, CharacterModel? character = null)
        {
            CombatManager.Instance.History.Clear();
            Player = Player.CreateForNewRun(character ?? (ninjaSlayer
                ? ModelDb.Character<NinjaSlayerCharacter>() : ModelDb.Character<Ironclad>()), UnlockState.all, 1);
            Player.InitializeSeed("orb-contract");
            State.AddPlayer(Player);
            Player.ResetCombatState();
#if NINJASLAYER_CHANNEL_PREVIEW
            _previousSelectors = RunManager.Instance.CardSelectorStack;
            AccessTools.Property(typeof(RunManager), nameof(RunManager.CardSelectorStack)).SetValue(
                RunManager.Instance, new MegaCrit.Sts2.Core.CardSelection.CardSelectorStack(this));
#endif
            Enemy = AddEnemy();
            FieldInfo field = AccessTools.Field(typeof(CombatManager), "_turnState");
            object turn = Activator.CreateInstance(field.FieldType, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null, [State], null)!;
            field.FieldType.GetProperty("IsInProgress")!.SetValue(turn, true);
            field.SetValue(CombatManager.Instance, turn);
            PowerCmd.Apply<EvokeObserver>(Choice, Player.Creature, 1, Player.Creature, null).GetAwaiter().GetResult();
        }

        public MegaCrit.Sts2.Core.Runs.RunState CreateRun(string seed)
        {
            var run = MegaCrit.Sts2.Core.Runs.RunState.CreateForTest([Player], seed: seed);
            // Replace the standalone fixture's NullRunState so native singleton hooks reach this combat.
            AccessTools.Field(typeof(CombatState), "<RunState>k__BackingField").SetValue(State, run);
#if NINJASLAYER_CHANNEL_PREVIEW
            AccessTools.Property(typeof(CombatState), nameof(CombatState.RunModels)).SetValue(State, run.RunModels);
#endif
            return run;
        }

        public Creature AddEnemy()
        {
            var enemy = new Creature(ModelDb.Monster<DampCultist>().ToMutable(), CombatSide.Enemy, null) { CombatState = State };
            AccessTools.Method(typeof(CombatState), "AttachCreature").Invoke(State, [enemy]);
            State.AddCreature(enemy);
            enemy.SetMaxHpInternal(1000);
            enemy.SetCurrentHpInternal(1000);
            return enemy;
        }

        public CardModel Card()
        {
            CardModel card = State.CreateCard<StrikeIronclad>(Player);
            PileType.Hand.GetPile(Player).AddInternal(card, -1, silent: true);
            return card;
        }

        public void Dispose()
        {
            Player.PlayerCombatState!.AfterCombatEnd();
#if NINJASLAYER_CHANNEL_PREVIEW
            AccessTools.Property(typeof(RunManager), nameof(RunManager.CardSelectorStack)).SetValue(
                RunManager.Instance, _previousSelectors);
#endif
        }
    }
}
