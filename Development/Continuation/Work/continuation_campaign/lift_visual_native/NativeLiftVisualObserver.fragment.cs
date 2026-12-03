    [Serializable] public sealed class LiftVisualRecord
    {
        public string phase, nativeStage, text, snapshotPath, captureSource;
        public int frame, floor;
        public float stageTime;
        public List<string> pngs = new();
        public List<int> widths = new(), heights = new();
        public double captureWallMs;
    }
    bool liftCaptureArmed;
    readonly HashSet<string> liftCapturedStages = new();
    static readonly System.Reflection.BindingFlags LiftReadFlags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
    void LateUpdate()
    {
        if (!liftCaptureArmed || closed) return;
        try
        {
            var root = GameObject.Find("CampaignLiftTransition");
            if (!root) return;
            var lift = root.GetComponent<CampaignLiftTransition>();
            if (!lift || !CampaignLiftTransition.IsActive) throw new InvalidOperationException("Lift observation requires actual native component");
            string stage = typeof(CampaignLiftTransition).GetField("_stage", LiftReadFlags).GetValue(lift).ToString();
            float stageTime = (float)typeof(CampaignLiftTransition).GetField("_time", LiftReadFlags).GetValue(lift);
            string phase = stage == "Closing" && stageTime >= .2f ? "departure"
                : stage == "Moving" && stageTime >= 1f ? "moving"
                : stage == "Opening" && stageTime >= .25f ? "arrival" : null;
            if (phase == null || liftCapturedStages.Contains(phase)) return;
            var label = root.GetComponentsInChildren<TMPro.TextMeshPro>(true).Single(t => t.name == "CabinFloorIndicator");
            var camera = root.GetComponentsInChildren<Camera>(true).Single(t => t.name == "LiftPassengerCamera");
            string expected = phase == "departure" ? "02" : phase == "moving" ? "↑  03" : "03";
            if (label.text != expected || Mathf.Abs(label.transform.localPosition.z + 4.32f) > .0001f)
                throw new InvalidOperationException("Native lift indicator source/text differs from frozen review contract");
            // Read only: a genuine rendered TMP mesh must have reached this native frame already.
            var glyphText = new string(label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c => c.isVisible).Select(c => c.character).ToArray());
            if (glyphText != expected.Replace(" ", "")) return;
            var record = new LiftVisualRecord { phase = phase, nativeStage = stage, frame = Time.frameCount, floor = G.CurrentFloor, stageTime = stageTime, text = label.text, captureSource = "native LiftPassengerCamera rendered by installed Pipeline at requested resolution; overlay=false; no scaled screenshot" };
            double started = CpuMs;
            var captureType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.Pipeline.Editor.Commands.Capture.CaptureCommands")).FirstOrDefault(t => t != null);
            var method = captureType?.GetMethod("CaptureGameView", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (method == null || method.GetParameters().Length != 8) throw new InvalidOperationException("Installed Pipeline camera capture contract unavailable");
            var beforePosition = camera.transform.position; var beforeRotation = camera.transform.rotation; var beforeTarget = camera.targetTexture;
            foreach (var size in new[] { new Vector2Int(1920,1080), new Vector2Int(1280,720) })
            {
                string path = Path.Combine(report.output, "lift-" + phase + "-" + size.x + "x" + size.y + ".png");
                var result = method.Invoke(null, new object[] { size.x, size.y, "LiftPassengerCamera", path, false, 0, "camera", "false" });
                var type = result.GetType();
                if ((int)type.GetProperty("Width").GetValue(result) != size.x || (int)type.GetProperty("Height").GetValue(result) != size.y
                    || (string)type.GetProperty("Source").GetValue(result) != "camera:LiftPassengerCamera" || !File.Exists(path))
                    throw new InvalidOperationException("Native lift capture did not produce requested camera output");
                if (camera.targetTexture != beforeTarget || camera.transform.position != beforePosition || camera.transform.rotation != beforeRotation)
                    throw new InvalidOperationException("Pipeline review capture failed to restore native camera state");
                record.pngs.Add(path);record.widths.Add(size.x);record.heights.Add(size.y);report.screenshots.Add(path);
            }
            record.snapshotPath = Path.Combine(report.output,"lift-"+phase+"-read-indicator.json");
            File.WriteAllText(record.snapshotPath, Newtonsoft.Json.JsonConvert.SerializeObject(ReadNativeIndicator(), Newtonsoft.Json.Formatting.Indented));
            record.captureWallMs = CpuMs-started;
            report.liftVisuals.Add(record);liftCapturedStages.Add(phase);Save();
        }
        catch (Exception ex) { Finish("FAIL", "Native lift visual observation: " + ex); }
    }
