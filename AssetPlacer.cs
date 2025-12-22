using BepInEx;
using BepInEx.Logging;
using BepInEx.Configuration;
using System.IO;
using System.Linq;
using UnityEngine;
using System;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.Globalization;

namespace AssetPlacer
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class AssetPlacer : BaseUnityPlugin
    {
        public static AssetPlacer Instance { get; private set; } = null!;
        internal new static ManualLogSource Logger { get; private set; } = null!;

        internal Dictionary<int, string[]> PrefabSettings { get; private set; } = [];

        internal static string objectPrefix = "TBAssetPlacer_";

        internal static List<GameObject> GameObjects { get; private set; } = [];

        private static string contentFolder = "AssetPlacer";

        private string ConfigContentPath => Path.Combine(Paths.ConfigPath, "AssetPlacer");

        private void Awake()
        {
            Logger = base.Logger;
            Instance = this;

            int value = Config.Bind<int>("General", "PrefabCount", 1, new ConfigDescription("How many prefab configurations should be created?", new AcceptableValueRange<int>(0, 1000), Array.Empty<object>())).Value + 1;
            bool inConfig = Config.Bind<bool>("General", "UseConfigFolder", true, "Should assets be looked up from the config folder? Creates the folder if doesnt exist yet.").Value;
            bool inPlugins = Config.Bind<bool>("General", "UsePluginsFolder", true, "Should assets be looked up from the plugins folder?").Value;
            contentFolder = Config.Bind<string>("General", "FolderName", "AssetPlacer", "Name of folder to look for assets from in plugins.").Value;

            Logger.LogDebug("ConfigContent path is: " + ConfigContentPath);

            if (inConfig)
            {
                if (!CreatePaths(ConfigContentPath))
                {
                    AddAssets(ConfigContentPath);
                }
            }

            if (inPlugins)
            {
                string[] bundleFolders = Directory.GetDirectories(Paths.PluginPath, contentFolder, SearchOption.AllDirectories);
                foreach (string folder in bundleFolders)
                {
                    Logger.LogDebug($"Adding assets from {folder}");
                    AddAssets(folder);
                }
            }

            for (int i = 1; i < value; i++)
            {
                string prefabName = Config.Bind<string>(string.Format("Prefab{0}", i), string.Format("Prefab{0}Name", i.ToString()), "name", string.Format("Name of Prefab {0}. Names of the prefabs can be seen ", i.ToString())).Value.Trim();
                string prefabMoonList = Config.Bind<string>(string.Format("Prefab{0}", i), string.Format("Prefab{0}SceneList", i.ToString()), "CompanyBuilding", string.Format("Scenes that Prefab {0} should spawn on. ex: (CompanyBuilding, Level2Assurance)", i.ToString())).Value;
                string prefabPosition = Config.Bind<string>(string.Format("Prefab{0}", i), string.Format("Prefab{0}Position", i.ToString()), "0 0 0", string.Format("The position of Prefab {0} (x y z)", i.ToString())).Value.Trim();
                string prefabRotation = Config.Bind<string>(string.Format("Prefab{0}", i), string.Format("Prefab{0}Rotation", i.ToString()), "0 0 0", string.Format("The rotation of Prefab {0} (x y z)", i.ToString())).Value.Trim();
                string prefabScale = Config.Bind<string>(string.Format("Prefab{0}", i), string.Format("Prefab{0}Scale", i.ToString()), "1 1 1", string.Format("The scale of Prefab {0} (x y z)", i.ToString())).Value.Trim();
                PrefabSettings.Add(i, [prefabName, prefabMoonList, prefabPosition, prefabRotation, prefabScale]);
            }
            Logger.LogDebug("GameObjects in array: " + GameObjects.Count().ToString());
            Logger.LogDebug("PrefabSettings in dictionary: " + PrefabSettings.Count().ToString());
            bool run = (GameObjects.Count() != 0 && PrefabSettings.Count() != 0) && (inConfig || inPlugins);
            if (run)
            {
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
            }

            Logger.LogInfo($"{MyPluginInfo.PLUGIN_GUID} v{MyPluginInfo.PLUGIN_VERSION} has loaded!");
        }

        private void AddAssets(string path)
        {
            try
            {
                string[] bundleFiles = Directory.GetFiles(path);
                Logger.LogDebug("Iterating assets");
                foreach (string bundleFile in bundleFiles)
                {
                    Logger.LogDebug("Iterating... " + bundleFile);
                    GameObject[] allAssets = AssetBundle.LoadFromFile(Path.Combine(path, bundleFile)).LoadAllAssets<GameObject>();
                    Logger.LogDebug("Assets length: " + allAssets.Length.ToString());
                    foreach (GameObject asset in allAssets)
                    {
                        Logger.LogInfo(string.Format("Inserting '{0}' to the GameObjects list.", asset.name));
                        GameObjects.Add(asset);
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogError("There was an exception while trying to iterate through the files to add assets to placeable assets list. " + e.Message);
            }
        }

        private bool CreatePaths(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                Logger.LogInfo("AssetBundles directory created.");
                return true;
            }
            return false;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            Logger.LogDebug("Scene Loaded: " + scene.name);
            foreach (KeyValuePair<int, string[]> entry in PrefabSettings)
            {
                if (entry.Value[1].Contains(scene.name)){
                    foreach (GameObject g in GameObjects)
                    {
                        if (entry.Value[0] == g.name)
                        {
                            Vector3 pos = ParseVector3FromString(entry.Value[2]);
                            Vector3 rot = ParseVector3FromString(entry.Value[3]);
                            Vector3 sca = ParseVector3FromString(entry.Value[4]);
                            Logger.LogDebug($"Spawnning object {g.name} at {pos}, {rot}, {sca}");
                            Quaternion q = Quaternion.identity;
                            q.eulerAngles = rot;
                            GameObject spawnedObject = Instantiate(g, pos, q);
                            spawnedObject.transform.localScale = sca;
                            spawnedObject.name = objectPrefix + spawnedObject.name;
                        }
                    }
                }
            }
        }

        private void OnSceneUnloaded(Scene scene)
        {
            GameObject[] foundObjects = FindObjectsOfType<GameObject>();
            foreach (GameObject obj in foundObjects)
            {
                if (obj.name.Contains(objectPrefix))
                {
                    Logger.LogDebug($"Destroying object: {obj.name}");
                    Destroy(obj);
                }
            }
        }

        private static Vector3 ParseVector3FromString(string s)
        {
            try
            {
                string[] temp = s.Split(' ');
                return new Vector3(float.Parse(temp[0].Trim(), CultureInfo.InvariantCulture), float.Parse(temp[1].Trim(), CultureInfo.InvariantCulture), float.Parse(temp[2].Trim(), CultureInfo.InvariantCulture));
            }
            catch (IndexOutOfRangeException e)
            {
                Logger.LogError("Specified string could not be parsed for a Vector3. Please use the correct format. Example: '-14.6 4.6 0' " + e.Message);
            }
            catch (ArgumentOutOfRangeException e)
            {
                Logger.LogError("Specified string could not be parsed for a Vector3. Please use the correct format. Example: '-14.6 4.6 0' " + e.Message);
            }
            catch (ArgumentNullException e)
            {
                Logger.LogError("ArgumentNullException while trying to parse Vector3. " + e.Message);
            }
            catch (FormatException e)
            {
                Logger.LogError("FormatException while trying to parse Vector3. " + e.Message);
            }
            return new Vector3();
        }
    }
}
