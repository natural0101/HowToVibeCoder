from pathlib import Path
import shutil
base=Path(__file__).parent
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
paths=['Assets/Scripts/Runtime/Environment/BreakableGlassPanel.cs','Assets/Scripts/Runtime/Core/WorldSignLocalizer.cs']
for rel in paths:
    original=root/rel;backup=base/'backup'/original.name
    if not backup.exists():shutil.copyfile(original,backup)
    s=backup.read_text(encoding='utf-8-sig')
    if original.name=='BreakableGlassPanel.cs':
        s=s.replace('if (ShatterSound) AudioSource.PlayClipAtPoint(ShatterSound, hitWorldPoint);', '''var audio = HowToVibeCoder.Audio.StudioAudioSystem.Instance;
            if (audio != null)
            {
                if (ShatterSound) audio.PlaySfxAtPoint(ShatterSound, hitWorldPoint);
                else audio.PlaySfxAtPoint("glass_break", hitWorldPoint);
            }''')
    else:
        s=s.replace('return LocalizationDB.T(origRu, origRu);','return LocalizationDB.Tr(origRu);')
        rules=(base.parent/'visual_staging/bitmap_rules.txt').read_text(encoding='utf-8-sig').rstrip()
        anchor='            ("ControlPanelScreen", "xerox_panel", false),'
        assert anchor in s
        s=s.replace(anchor,rules+'\n'+anchor)
    (base/original.name).write_text(s,encoding='utf-8')
print('Created tracked glass routing and table-backed world-sign fallback')
