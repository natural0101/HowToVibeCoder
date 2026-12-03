if (System.Diagnostics.Process.GetCurrentProcess().Id != 100084) throw new System.InvalidOperationException("Wrong owned Editor");
UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(0); return true;
