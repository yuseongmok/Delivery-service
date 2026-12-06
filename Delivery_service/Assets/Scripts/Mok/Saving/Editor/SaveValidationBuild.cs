#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DeliveryService.Mok.Saving.Editor
{
    public static class SaveValidationBuild
    {
        public static void Run()
        {
            var company=PlayerSettings.companyName;var product=PlayerSettings.productName;
            var target=UnityEditor.Build.NamedBuildTarget.Standalone;
            var defines=PlayerSettings.GetScriptingDefineSymbols(target);
            try
            {
                PlayerSettings.SetScriptingDefineSymbols(target,defines+(string.IsNullOrEmpty(defines)?"":";")+"URP_COMPATIBILITY_MODE");
                SaveSetup.CreatePrefabs();
                PlayerSettings.companyName="MokSaveValidation";PlayerSettings.productName="SaveValidation";
                var path=Path.GetFullPath("../.codex-work/SaveValidationPlayer/SaveValidation.exe");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                    scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                    locationPathName=path,target=BuildTarget.StandaloneWindows64,options=BuildOptions.Development
                });
                File.WriteAllText("../.codex-work/save-build-result.txt",result.summary.result+" errors="+result.summary.totalErrors);
                if(result.summary.result!=BuildResult.Succeeded)throw new Exception("Save validation build failed");
            }
            finally { PlayerSettings.companyName=company;PlayerSettings.productName=product;PlayerSettings.SetScriptingDefineSymbols(target,defines);AssetDatabase.SaveAssets(); }
            EditorApplication.Exit(0);
        }
    }
}
#endif
