#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Editor
{
    // Teaser-only capture: original scenes and gameplay scripts are never saved.
    public static partial class TeaserFilmCapture
    {
        const string Output = "../Documents/DeliveryService_티저/연출_v61/";
        static Camera camera;
        static RenderTexture target;
        static Texture2D pixels;
        static System.Diagnostics.Process encoder;
        static int frame;
        static readonly System.Collections.Generic.Dictionary<SkinnedMeshRenderer,MeshRenderer> baked = new System.Collections.Generic.Dictionary<SkinnedMeshRenderer,MeshRenderer>();
        static void Open(string name)
        {
            Directory.CreateDirectory(Output);
            frame = 0;
            target = new RenderTexture(1920, 1080, 24) { antiAliasing = 2 };
            pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            var info = new System.Diagnostics.ProcessStartInfo {
                FileName = Path.GetFullPath("../.codex-work/video-tools/ffmpeg-9.0.2-essentials_build/bin/ffmpeg.exe"),
                Arguments = "-y -v error -f rawvideo -pixel_format rgb24 -video_size 1920x1080 -framerate 30 -i pipe:0 -vf vflip -c:v libx264 -preset fast -crf 17 -pix_fmt yuv420p \"" + Path.GetFullPath(Output + name + ".mp4") + "\"",
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true
            };
            encoder = System.Diagnostics.Process.Start(info);
        }
        static void Frame(string name)
        {
            // Batch edit-mode renders do not run the normal skinning player loop.
            // Bake the current rig pose for this frame so contact animation is visible.
            var visible=Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(s=>s.enabled&&s.gameObject.activeInHierarchy).ToArray();
            foreach(var skin in visible)
            {
                if(!baked.TryGetValue(skin,out var rendered)||!rendered)
                {
                    var proxy=new GameObject("Teaser frame skin");proxy.transform.SetParent(skin.transform,false);
                    var filter=proxy.AddComponent<MeshFilter>();filter.sharedMesh=new Mesh();
                    rendered=proxy.AddComponent<MeshRenderer>();rendered.sharedMaterials=skin.sharedMaterials;baked[skin]=rendered;
                }
                skin.BakeMesh(rendered.GetComponent<MeshFilter>().sharedMesh);
                skin.enabled=false;rendered.enabled=true;
            }
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); pixels.Apply();
            var data = pixels.GetRawTextureData(); encoder.StandardInput.BaseStream.Write(data, 0, data.Length);
            if (frame % 30 == 15) File.WriteAllBytes(Output + name + "-" + frame + ".png", pixels.EncodeToPNG());
            camera.targetTexture = previous; RenderTexture.active = active; frame++;
            foreach(var skin in visible){skin.enabled=true;baked[skin].enabled=false;}
        }
        static void Close()
        {
            encoder.StandardInput.Close(); encoder.WaitForExit(30000);
            if (encoder.ExitCode != 0) throw new Exception("Video encoder failed");
            encoder.Dispose(); target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(pixels);
        }
        public static void Render()
        {
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/PrisonAftermath.unity");
                Directory.CreateDirectory("Assets/MokTeaser");
                var film = Object.FindFirstObjectByType<AftermathFilm>();
                film.autoStart = false;
                foreach (var canvas in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) canvas.gameObject.SetActive(false);
                camera = film.film; camera.enabled = true;
                EditorSceneManager.SaveScene(scene, "Assets/MokTeaser/TeaserShopV8.unity");
                var actors = film.GetComponentsInChildren<AftermathActor>(true);
                foreach (var actor in actors) if (actor.animator) { actor.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate; foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))skin.updateWhenOffscreen=true; actor.animator.Rebind(); actor.animator.Update(0); }
                film.firstPerson.box.localScale*=.78f;
                Open("shop-cinematic");
                int[] shots = {9, 13};
                int[] frames = {30, 60};
                for (int s = 0; s < shots.Length; s++)
                {
                    int index = shots[s];
                    foreach (var shot in film.shots) if (shot.set) shot.set.SetActive(shot.set == film.shots[index].set);
                    if (index == 9) { film.ApplyShot(7, 1); film.ApplyShot(8, 1); }
                    for (int n = 0; n < frames[s]; n++)
                    {
                        foreach (var actor in actors) if (actor.gameObject.activeInHierarchy && actor.animator) actor.animator.Update(1f / 30);
                        film.ApplyShot(index, index==9 ? Mathf.Lerp(.35f,1,n/(float)(frames[s]-1)) : n/(float)(frames[s]-1));
                        if(index==9) { var start=film.shots[13].motions.First(m=>m.actor==film.firstPerson.shopPlayer).from; camera.transform.position=start.position+Vector3.up*1.72f+start.forward*.14f; camera.transform.LookAt(Vector3.Lerp(film.firstPerson.mingi.transform.position+Vector3.up*1.5f,film.firstPerson.box.position-Vector3.up*.10f,Ease(.30f,.95f,n/30f))); camera.fieldOfView=68; }
                        if(index==13) { var fp=film.firstPerson; var start=film.shots[13].motions.First(m=>m.actor==fp.shopPlayer).from; camera.transform.position=start.position+Vector3.up*1.72f+start.forward*.14f; camera.fieldOfView=68; camera.transform.LookAt(fp.box.position-Vector3.up*.10f); fp.shopPlayer.reach=Ease(.12f,.42f,n/60f); fp.mingi.reach=1-Ease(.55f,.72f,n/60f); }
                        foreach (var actor in actors) if (actor.gameObject.activeInHierarchy) typeof(AftermathActor).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(actor, null);
                        Frame("shop");
                    }
                }
                Close();
                File.WriteAllText(Output + "capture-status.txt", "PASS: 90 frames of real Unity animated first-person shop footage. Original scenes unchanged.\n");
                RenderThreat(film);
                RenderPrison();
            }
            catch (Exception e) { File.WriteAllText(Output + "capture-error.txt", e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
        }
    }
}
#endif










