using System;
using System.IO;
using Newtonsoft.Json;
using FogDroplet_imageProcessing.Models;

namespace FogDroplet_imageProcessing.Configs
{
    public static class ConfigManager
    {
        private static readonly string ConfigPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AppSettings.json");

        public static AppSettings Load()
        {
            if (!File.Exists(ConfigPath))
            {
                var def = new AppSettings();
                Save(def);
                return def;
            }

            try
            {
                string json = File.ReadAllText(ConfigPath);
                return JsonConvert.DeserializeObject<AppSettings>(json) ?? new AppSettings();
            }
            catch
            {
                return new AppSettings();
            }
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                string json = JsonConvert.SerializeObject(settings, Formatting.Indented);
                File.WriteAllText(ConfigPath, json);
            }
            catch
            {
                // 忽略配置写入失败
            }
        }
    }
}