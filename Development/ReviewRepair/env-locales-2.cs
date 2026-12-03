using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using TMPro;
using HowToVibeCoder.Core;

var source = UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include,FindObjectsSortMode.None)
    .Where(t=>t.name.EndsWith("Inscription")).ToArray();
var localizer=WorldSignLocalizer.EnsureInScene();
string before=LocalizationDB.CurrentLanguage;
bool prefExists=PlayerPrefs.HasKey("HTVC_Language");string pref=PlayerPrefs.GetString("HTVC_Language","");
var rows=new List<object>();var failures=new List<string>();var bitmaps=new List<object>();
var entries=(IEnumerable)typeof(WorldSignLocalizer).GetField("_mats",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(localizer);
try {
    foreach(var lang in new[]{"ru","en","zh"}) {
        LocalizationDB.SetLanguage(lang);
        await Task.Delay(150);
        foreach(var t in source) {
            t.ForceMeshUpdate(true,true);
            if(lang!="ru"&&Regex.IsMatch(t.text,"[А-Яа-яЁё]"))failures.Add(t.name+": untranslated "+lang+" "+t.text);
            string plain=Regex.Replace(t.text,"<[^>]+>","");
            if(lang=="zh"&&Regex.Matches(plain,"[A-Za-z]{3,}").Cast<Match>().Any(m=>!new[]{"GPU","NOC","NDA","III"}.Contains(m.Value)))
                failures.Add(t.name+": Latin prose in Chinese "+t.text);
            if(t.isTextOverflowing||t.isTextTruncated)failures.Add(t.name+": overflow "+lang);
            if(t.text.IndexOfAny(new[]{'•','·','∙','‧'})>=0)failures.Add(t.name+": decorative separator");
            if(!t.font||Enumerable.Range(0,t.textInfo.characterCount).Select(i=>t.textInfo.characterInfo[i])
                .Any(c=>!char.IsWhiteSpace(c.character)&&!char.IsControl(c.character)&&c.elementType==TMP_TextElementType.Character&&(!c.fontAsset||!c.fontAsset.HasCharacter(c.character,true,false))))
                failures.Add(t.name+": missing glyph "+lang);
            rows.Add(new{lang,name=t.name,text=t.text,width=t.rectTransform.rect.width,height=t.rectTransform.rect.height,active=t.isActiveAndEnabled});
        }
        foreach(var entry in entries) {
            Type type=entry.GetType();
            string key=(string)type.GetField("BaseKey").GetValue(entry);
            if(!key.StartsWith("review_"))continue;
            var mat=(Material)type.GetField("Mat").GetValue(entry);
            var props=(string[])type.GetField("BaseProps").GetValue(entry);
            if(lang!="ru") {
                var expected=(Texture2D)typeof(WorldSignLocalizer).GetMethod("LoadDecalTex",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(localizer,new object[]{key+"_"+lang+".png"});
                if(!expected)failures.Add(key+": localized bitmap missing "+lang);
                if(GameAssetRegistry.Instance==null||!GameAssetRegistry.Instance.GetTexture("Decals",key+"_"+lang+".png"))
                    failures.Add(key+": bitmap absent from player registry "+lang);
                if(!mat||props.Length==0||props.Any(p=>mat.GetTexture(p)!=expected))failures.Add(key+": localized bitmap not bound "+lang);
            }
            bitmaps.Add(new{lang,key,material=mat?mat.name:"missing",textures=props.Select(p=>mat.GetTexture(p)?mat.GetTexture(p).name:"missing").ToArray()});
        }
    }
} finally {
    LocalizationDB.SetLanguage(before);
    if(prefExists)PlayerPrefs.SetString("HTVC_Language",pref);else PlayerPrefs.DeleteKey("HTVC_Language");PlayerPrefs.Save();
}
if(bitmaps.Count==0)failures.Add("No review bitmap materials registered; rebuild this floor with the visual assets.");
return new{scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,status=failures.Count==0?"PASS":"FAIL",signs=source.Length,failures,rows,bitmaps};
