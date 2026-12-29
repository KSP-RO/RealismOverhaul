using System;
using System.Collections.Generic;
using SaveUpgradePipeline;
using UnityEngine;

namespace RealismOverhaul
{
    [UpgradeModule(LoadContext.SFS | LoadContext.Craft, sfsNodeUrl = "GAME/FLIGHTSTATE/VESSEL/PART", craftNodeUrl = "PART")]
    public class MECEngineConfigUpgrade : UpgradeScript
    {
        public override string Name { get => "RO MEC Config Upgrader"; }
        public override string Description { get => "Updates Engines configs from outdated to new"; }
        public override Version EarliestCompatibleVersion { get => new Version(0, 0, 0); }
        public override Version TargetVersion
        {
            get
            {
                LoadData();
                return targetVersion;
            }
        }
        //protected override bool CheckMaxVersion(Version v) => true; // Upgrades are ProcParts-dependent, not KSP version.
        protected override TestResult VersionTest(Version v)
        {
            LoadData();

            currentVersion = v;
            var result = base.VersionTest(v);
            if (result == TestResult.Upgradeable)
            {
                for (int i = 0; i < upgrades.Count; ++i)
                {
                    // Find the first version greater than our input version
                    versionToGetUpgradesFrom = upgrades.Keys[i];
                    if (versionToGetUpgradesFrom > v)
                        break;
                }
                Debug.Log($"[RealismOverhaul] Engine Confing Upgrade pipeline, target version is {TargetVersion} and upgrading version is {versionToGetUpgradesFrom} from current version {currentVersion}");
            }
            // no need to set in the else case,
            // we're not going to run.
            return result;
        }

        const string Separator = "$";

        protected static readonly SortedList<Version, Dictionary<string, string>> upgrades = new SortedList<Version, Dictionary<string, string>>();
        protected static bool hasLoadedData = false;
        protected static Version targetVersion = new Version(0, 0, 0);

        protected Version versionToGetUpgradesFrom;
        protected Version currentVersion;

        protected static void LoadData()
        {
            if (hasLoadedData)
                return;

            foreach (var node in GameDatabase.Instance.GetConfigNodes("ROMECCONFIGUPGRADES"))
            {
                foreach (ConfigNode n in node.nodes)
                {
                    Version v = new Version(n.name);
                    if (v > targetVersion)
                        targetVersion = v;

                    // Prevent duplicate nodes
                    Dictionary<string, string> dict;
                    if (!upgrades.TryGetValue(v, out dict))
                    {
                        dict = new Dictionary<string, string>();
                        upgrades.Add(v, dict);
                    }
                    foreach (ConfigNode.Value kvp in n.values)
                        dict[kvp.name] = kvp.value;
                }
            }

            // Now, add all newer-than configs to older nodes
            for (int i = 0; i < upgrades.Count; ++i)
            {
                var dict = upgrades.Values[i];
                for (int j = i + 1; j < upgrades.Count; ++j)
                {
                    var dict2 = upgrades.Values[j];
                    foreach (var kvp in dict2)
                        dict[kvp.Key] = kvp.Value;
                }
            }

            hasLoadedData = true;
        }

        protected string GetConfigString(ConfigNode mecNode)
        {
            string configName = mecNode.GetValue("configuration");

            if (string.IsNullOrEmpty(configName))
                return configName;

            string subConfigName = mecNode.GetValue("activePatchName");
            if (!string.IsNullOrEmpty(subConfigName))
                configName = configName + Separator + subConfigName;

            return configName;
        }

        protected bool TestEngineConfig(ConfigNode mecNode)
        {
            LoadData();

            string configName = GetConfigString(mecNode);

            if (string.IsNullOrEmpty(configName))
                return false;

            return upgrades[versionToGetUpgradesFrom].ContainsKey(configName);
        }

        public override TestResult OnTest(ConfigNode node, LoadContext loadContext, ref string nodeName)
        {
            nodeName = NodeUtil.GetPartNodeNameValue(node, loadContext);
            TestResult res = TestResult.Pass;
            if (node.GetNode("MODULE", "name", "ModuleEngineConfigs") is ConfigNode mecNode)
                res = TestEngineConfig(mecNode) ? TestResult.Upgradeable : TestResult.Pass;
            return res;
        }

        public override void OnUpgrade(ConfigNode node, LoadContext loadContext, ConfigNode parentNode)
        {
            LoadData();
            var mecNode = node.GetNode("MODULE", "name", "ModuleEngineConfigs");
            string oldConfig = GetConfigString(mecNode);
            string newConfig;
            string newSubConfig = string.Empty;
            if (!upgrades[versionToGetUpgradesFrom].TryGetValue(oldConfig, out newConfig))
            {
                // Should never hit, since we do OnTest first, but...
                Debug.LogError($"[RealismOverhaul] UpgradePipeline error: couldn't find oldconfig {oldConfig} in set of configs to upgrade! Context {loadContext} updated part {NodeUtil.GetPartNodeNameValue(node, loadContext)}");
                return;
            }
            int idx = newConfig.IndexOf(Separator);
            if (idx != -1)
            {
                newSubConfig = newConfig.Substring(idx + 1);
                newConfig = newConfig.Substring(0, idx);
            }
            mecNode.SetValue("configuration", newConfig);
            if (string.IsNullOrEmpty(newSubConfig))
                mecNode.RemoveValue("activePatchName");
            else
                mecNode.SetValue("activePatchName", newSubConfig, true);

            Debug.Log($"[RealismOverhaul] UpgradePipeline context {loadContext} updated part {NodeUtil.GetPartNodeNameValue(node, loadContext)} module ModuleEngineConfigs config {oldConfig} to {newConfig} with subconfig {newSubConfig}.");
        }
    }

    public class MECEngineConfigUpgrade_KCTBase : MECEngineConfigUpgrade
    {
        public override string Name { get => $"{base.Name} KCT-{nodeUrlSFS}"; }
        public override TestResult OnTest(ConfigNode node, LoadContext loadContext, ref string nodeName) =>
            loadContext == LoadContext.Craft ? TestResult.Pass : base.OnTest(node, loadContext, ref nodeName);
    }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/VABList/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT1 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/SPHList/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT2 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/VABWarehouse/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT3 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/SPHWarehouse/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT4 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/VABPlans/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT5 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/SPHPlans/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT6 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/LaunchComplex/BuildList/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT7 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/LaunchComplex/Warehouse/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT8 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/LaunchComplex/Plans/KCTVessel/ShipNode/PART")]
    public class MECEngineConfigUpgrade_KCT9 : MECEngineConfigUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS | LoadContext.Craft, sfsNodeUrl = "GAME/FLIGHTSTATE/VESSEL/PART", craftNodeUrl = "PART")]
    public class TankTypeUpgrade : UpgradeScript
    {
        public override string Name { get => "RO Tank Type Upgrader"; }
        public override string Description { get => "Switches tanks to their replacement tank types"; }
        public override Version EarliestCompatibleVersion { get => new Version(0, 0, 0); }
        public override Version TargetVersion
        {
            get
            {
                LoadData();
                return targetVersion;
            }
        }

        protected static readonly Dictionary<string, string> upgrades = new Dictionary<string, string>();
        protected static bool hasLoadedData = false;
        protected static Version targetVersion = new Version(0, 0, 0);

        protected static void LoadData()
        {
            if (hasLoadedData)
                return;
            hasLoadedData = true;

            foreach (var node in GameDatabase.Instance.GetConfigNodes("ROTANKTYPEUPGRADES"))
            {
                foreach (ConfigNode.Value kvp in node.values)
                {
                    if (kvp.name == "version")
                    {
                        var v = new Version(kvp.value);
                        if (v > targetVersion)
                            targetVersion = v;
                    }
                    else
                        upgrades[kvp.name] = kvp.value;
                }
            }
        }

        // Returns the new type if this saved part's tank type was removed from the part and its replacement is available, else null.
        protected static string GetNewType(ConfigNode node, LoadContext loadContext)
        {
            LoadData();
            var mftNode = node.GetNode("MODULE", "name", "ModuleFuelTanks");
            string oldType = mftNode?.GetValue("type");
            if (string.IsNullOrEmpty(oldType) || !upgrades.TryGetValue(oldType, out string newType))
                return null;

            // Craft files store "part = name_id"; part names never contain '_' (KSP turns it into '.').
            string partName = NodeUtil.GetPartNodeNameValue(node, loadContext);
            int idx = partName?.LastIndexOf('_') ?? -1;
            if (idx > 0)
                partName = partName.Substring(0, idx);

            var prefabMft = PartLoader.getPartInfoByName(partName)?.partConfig?.GetNode("MODULE", "name", "ModuleFuelTanks");
            if (prefabMft == null)
                return null;
            var available = prefabMft.GetValues("typeAvailable");
            // No typeAvailable means every type is allowed, so nothing was removed.
            if (available.Length == 0 || Array.IndexOf(available, oldType) >= 0 || Array.IndexOf(available, newType) < 0)
                return null;
            return newType;
        }

        public override TestResult OnTest(ConfigNode node, LoadContext loadContext, ref string nodeName)
        {
            nodeName = NodeUtil.GetPartNodeNameValue(node, loadContext);
            return GetNewType(node, loadContext) != null ? TestResult.Upgradeable : TestResult.Pass;
        }

        public override void OnUpgrade(ConfigNode node, LoadContext loadContext, ConfigNode parentNode)
        {
            string newType = GetNewType(node, loadContext);
            if (newType == null)
                return;
            var mftNode = node.GetNode("MODULE", "name", "ModuleFuelTanks");
            string oldType = mftNode.GetValue("type");
            mftNode.SetValue("type", newType);
            Debug.Log($"[RealismOverhaul] UpgradePipeline context {loadContext} updated part {NodeUtil.GetPartNodeNameValue(node, loadContext)} module ModuleFuelTanks type {oldType} to {newType}.");
        }
    }

    public class TankTypeUpgrade_KCTBase : TankTypeUpgrade
    {
        public override string Name { get => $"{base.Name} KCT-{nodeUrlSFS}"; }
        public override TestResult OnTest(ConfigNode node, LoadContext loadContext, ref string nodeName) =>
            loadContext == LoadContext.Craft ? TestResult.Pass : base.OnTest(node, loadContext, ref nodeName);
    }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/VABList/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT1 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/SPHList/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT2 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/VABWarehouse/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT3 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/SPHWarehouse/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT4 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/VABPlans/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT5 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/SPHPlans/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT6 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/LaunchComplex/BuildList/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT7 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/LaunchComplex/Warehouse/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT8 : TankTypeUpgrade_KCTBase { }

    [UpgradeModule(LoadContext.SFS, sfsNodeUrl = "GAME/SCENARIO/KSC/LaunchComplex/Plans/KCTVessel/ShipNode/PART")]
    public class TankTypeUpgrade_KCT9 : TankTypeUpgrade_KCTBase { }
}