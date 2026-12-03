using System;
using System.Linq;
using System.Reflection;
var asm=typeof(UnityEditor.Editor).Assembly;
var flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
return new {types=new[]{"UnityEditor.GameView","UnityEditor.GameViewSizes","UnityEditor.GameViewSizeGroup","UnityEditor.GameViewSize"}.Select(n=>new{
    name=n, methods=asm.GetType(n)?.GetMethods(flags).Where(m=>m.Name.Contains("Size")||m.Name.Contains("Group")).Select(m=>m.ToString()).ToArray(),
    constructors=asm.GetType(n)?.GetConstructors(flags).Select(c=>c.ToString()).ToArray(),
    properties=asm.GetType(n)?.GetProperties(flags).Where(p=>p.Name.Contains("Size")||p.Name=="instance"||p.Name.Contains("selected")).Select(p=>p.ToString()).ToArray()
}).ToArray()};
