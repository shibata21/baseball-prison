using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

// After every Web build, adds a guard to index.html: when the browser refuses a mouse-lock request
// (a click while the page is still loading, or right after Esc), Unity's loader treats the rejected
// promise as a fatal error, shows an alert and the game stops. The refusal is harmless, so it is ignored.
public static class WebBuildPatch
{
    const string Marker = "/* pointer-lock-guard */";

    const string Guard = Marker + @"
      window.addEventListener(""unhandledrejection"", function (e) {
        var r = e && e.reason;
        var text = r ? ((r.name || """") + "" "" + (r.message || r)) : """";
        if (/pointer ?lock|WrongDocumentError|exited the lock/i.test(text)) {
          e.preventDefault();
          e.stopImmediatePropagation();
        }
      }, true);
";

    // Build files get a hash in their name. Without this, a browser can pair a cached old file with a
    // new one right after a deploy and the game crashes on load ("function signature mismatch").
    class HashedNames : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            if (report.summary.platform == BuildTarget.WebGL) PlayerSettings.WebGL.nameFilesAsHashes = true;
        }
    }

    [PostProcessBuild]
    public static void OnPostprocessBuild(BuildTarget target, string path)
    {
        if (target != BuildTarget.WebGL) return;
        string index = Path.Combine(path, "index.html");
        if (!File.Exists(index)) return;
        string html = File.ReadAllText(index);
        if (html.Contains(Marker)) return;
        int i = html.IndexOf("<script>");
        if (i < 0) { Debug.LogWarning("[WebBuildPatch] no <script> tag found in index.html"); return; }
        html = html.Insert(i + "<script>".Length, "\n      " + Guard);
        File.WriteAllText(index, html);
        Debug.Log("[WebBuildPatch] pointer-lock guard added to index.html");
    }
}
