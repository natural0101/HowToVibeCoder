using System.Collections.Generic;
using HowToVibeCoder.Core;
using TMPro;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed partial class SecurityDirectory
    {
        private readonly List<(Transform ready, Transform filed, int mask)> readouts = new();
        private int lastSignals = -1;
        private readonly Transform[] archiveStates = new Transform[4];

        // Pure display state. The same masks drive collected keys, isolated
        // readers, reopened saves and the shared office.
        private void Update()
        {
            if (!_floor) return;
            if (AuditFile.Enabled) RefreshCaseProps();
            int bits = _floor.KeyMask | (_floor.LaserMask << 2) | (_floor.TestingCameraLine ? 32 : 0)
                    | (_floor.BossActive ? 64 : 0) | (_floor.ReadyForBoss ? 128 : 0)
                    | (_floor.Boss && _floor.Boss.Defeated ? 256 : 0);
            if (bits == lastSignals) return;
            lastSignals = bits;
            int state = (bits & 256) != 0 ? 3 : (bits & 64) != 0 ? 2 : (bits & 128) != 0 ? 1 : 0;
            for (int i = 0; i < archiveStates.Length; ++i)
                if (archiveStates[i]) archiveStates[i].gameObject.SetActive(i == state);
            foreach (var (ready, filed, mask) in readouts)
            {
                bool placed = (bits & mask) != 0;
                ready.gameObject.SetActive(!placed);
                filed.gameObject.SetActive(placed);
            }
        }

        private void Instruments()
        {
            if (!_floor.EntryAnchor || !_floor.EntryAnchor.parent) return;
            var stations = _floor.EntryAnchor.parent;
            var dark = Finish(new Color32(13, 30, 36, 255), false);
            var paper = Finish(new Color32(244, 234, 212, 255), true);
            var report = Finish(new Color32(246, 239, 220, 255), true);
            report.name = SecurityFixtures.ReportStock;
            report.SetFloat("_Metallic", .013f);
            report.SetFloat("_Smoothness", .17f);
            var cyan = Finish(new Color32(76, 195, 190, 255), false);
            const string Steel = "#9ED3D7", Green = "#89EDBE", Warm = "#FFCC80";
            void Type(Transform parent, float x, float y, float width, float height, string a,
                string b, string c, string color = null, bool bend = false)
            {
                string Ink(string message) => color == null ? message : "<color=" + color + ">" + message + "</color>";
                var line = Node(parent, "Type", Vector3.up * y);
                Letter(line, x, width, height, Stop.None, Ink(a), Ink(b), Ink(c));
                if (bend) line.GetComponentInChildren<TextMeshPro>().OnPreRenderText += WrapGlass;
            }
            Transform Glass(Transform item, Vector3 pos, string label = "Display")
            {
                var screen = Node(item, label, pos, 180);
                screen.localScale = Vector3.one * .1f;
                return screen;
            }
            var controls = stations.GetComponentsInChildren<Floor4Station>(true);
            if (AuditFile.Enabled) FitCaseProps(stations, controls);
            foreach (Transform item in stations)
            {
                if (item.name == "f4_biometric_reader")
                {
                    var station = System.Array.Find(controls, s =>
                        (s.Kind is Floor4StationKind.BiometricKey or Floor4StationKind.LaserNode) &&
                        (s.transform.position - item.position).sqrMagnitude < .13f);
                    if (!station || !Replace(item, "Biometric status", dark)) continue;
                    bool key = station.Kind == Floor4StationKind.BiometricKey;
                    int index = station.Index;
                    var lcd = Glass(item, new Vector3(0, 1.3f, .1187f));
                    var ready = Node(lcd, "Available", Vector3.zero);
                    var filed = Node(lcd, "Recorded", Vector3.zero);
                    readouts.Add((ready, filed, 1 << (index + (key ? 0 : 2))));
                    Type(lcd, 0, .912f, 2.45f, .206f, "ДОПУСК 04", "ACCESS 04", "门禁 04", Steel);
                    Plate(lcd, new Vector3(0, .625f, -.001f), 2.337f, .023f, .003f, cyan);
                    if (key && AuditFile.Enabled)
                    {
                        string id = (index + 1).ToString("00");
                        Type(lcd, 0, .098f, 2.45f, .29f, "БИОКЛЮЧ " + id, "KEY " + id, "密钥 " + id, Steel);
                        Type(ready, 0, -.361f, 2.45f, .324f, "ЗАБРАТЬ", "TAKE", "领取", Green);
                        Type(filed, 0, -.361f, 2.48f, .285f, "ПОЛУЧЕН", "COLLECTED", "已获取", Steel);
                    }
                    else if (key)
                    {
                        Type(ready, 0, .098f, 2.52f, .285f, "ПРИЛОЖИТЕ", "PLACE YOUR", "请放上", Green);
                        Type(ready, 0, -.361f, 2.45f, .324f, "ЛАДОНЬ", "PALM", "手掌", Green);
                        Type(filed, 0, .098f, 2.52f, .278f, "БИОКЛЮЧ", "KEY", "密钥", Steel);
                        Type(filed, 0, -.361f, 2.48f, .285f, "ПОЛУЧЕН", "COLLECTED", "已获取", Steel);
                    }
                    else
                    {
                        string id = (index + 1).ToString("00");
                        Type(lcd, 0, .132f, 2.42f, .307f, "УЗЕЛ " + id, "NODE " + id, "节点 " + id);
                        Type(ready, 0, -.388f, 2.47f, .25f, "ПИТАНИЕ", "POWER ON", "已通电", Warm);
                        Type(filed, 0, -.388f, 2.47f, .25f, "ОТКЛЮЧЁН", "ISOLATED", "已断电", Green);
                    }
                }
                else if (item.name == "upgrade_terminal" && Replace(item, "LCD upgrade", dark))
                {
                    var screen = Glass(item, new Vector3(0, 1.42f, -.0228f), "Supplies");
                    var open = Node(screen, "Open", Vector3.zero);
                    var locked = Node(screen, "Locked", Vector3.zero);
                    readouts.Add((open, locked, 64));
                    Type(screen, 0, 1.042f, 4.65f, .294f, "АРСЕНАЛ / 04", "ARSENAL / 04", "军械库 / 04", Steel);
                    Plate(screen, new Vector3(0, .679f, -.001f), 4.77f, .021f, .003f, cyan);
                    Type(screen, 0, .318f, 4.86f, .254f, "Снаряжение и расходники", "Equipment and supplies", "装备与消耗品");
                    Type(screen, 0, -.213f, 4.86f, .254f, "Улучшения за наличные", "Cash upgrades", "现金升级");
                    Type(open, 0, -.789f, 4.85f, .249f, "ТЕРМИНАЛ ГОТОВ", "TERMINAL READY", "终端就绪", Green);
                    Type(locked, 0, -.789f, 4.85f, .249f, "ДОСТУП ЗАКРЫТ", "ACCESS LOCKED", "暂时关闭", Warm);
                }
                else if (item.name.StartsWith("audit_terminal_", System.StringComparison.Ordinal)
                    && Replace(item, "LCD audit_", dark))
                {
                    var screen = Glass(item, new Vector3(0, 1.42f, -.0228f), "Terminal log");
                    string id = "0" + (item.name[^1] - '0' + 1);
                    Type(screen, 0, 1.042f, 4.65f, .294f, "АУДИТ / " + id, "AUDIT / " + id, "审计 / " + id, Green);
                    Plate(screen, new Vector3(0, .679f, -.001f), 4.77f, .021f, .003f, cyan);
                    void Log(float y, string ru, string en, string zh) =>
                        Type(screen, 0, y, 4.86f, .254f, ru, en, zh);
                    if (AuditFile.Enabled)
                    {
                        int n = item.name[^1] - '0';
                        string hour = AuditFile.Stamp(n);
                        Log(.318f, hour, hour, hour);
                        if (n == 0)
                        {
                            Log(-.213f, "Личные ключи: 18 из 18", "Personal keys: 18 of 18", "个人密钥：18 / 18");
                            Log(-.746f, "Пломба цела", "Seal intact", "封条完好");
                        }
                        else if (n == 1)
                        {
                            Log(-.213f, "Буфет / КВА-06", "Canteen / KVA-06", "食堂 / KVA-06");
                            Log(-.746f, "Код выдан. Обед получен", "Code issued. Lunch served", "已发码，已取餐");
                        }
                        else
                        {
                            Log(-.213f, "Архив / КВА-06", "Archive / KVA-06", "档案室 / KVA-06");
                            Log(-.746f, "Новый код не выдавался", "No new code issued", "未发新码");
                        }
                    }
                    else switch (item.name[^1])
                    {
                        case '0':
                            Log(.318f, "Вход в служебный контур", "Service network access", "进入服务网络");
                            Log(-.213f, "Источник: сервисный токен", "Source: service token", "来源：服务令牌");
                            Log(-.746f, "Личные ключи не применялись", "No personal keys used", "未使用个人密钥");
                            break;
                        case '1':
                            Log(.318f, "Повтор запроса обнаружен", "Request replay detected", "检测到请求重放");
                            Log(-.213f, "Подпись сессии совпадает", "Session signature matches", "会话签名匹配");
                            Log(-.746f, "Первичный токен не отозван", "Original token not revoked", "原始令牌尚未撤销");
                            break;
                        case '2':
                            Log(.318f, "Экспорт внутреннего архива", "Internal archive exported", "内部档案已导出");
                            Log(-.213f, "Цепочка событий сохранена", "Event chain preserved", "事件链已保存");
                            Log(-.746f, "Передайте вывод Виктории", "Report findings to Viktoria", "向维多利亚报告结论");
                            break;
                    }
                }
                else if (item.name == "f4_contract_lectern" && item.position.z < 0 &&
                    Replace(item, "Printed agreement", report))
                {
                    SecurityFixtures.FitRecord(item);
                    var page = Glass(item, new Vector3(-.0364f, 1.1513f, -.05411f), "Archive order");
                    page.localRotation = Quaternion.Euler(90, 0, 0);
                    const string Ink = "#1D313B";
                    Plate(page, new Vector3(0, .557f, -.001f), 3.14f, .022f, .003f, _trim);
                    if (item.position.z > -10)
                    {
                        Type(page, 0, .896f, 3.12f, .269f, "АРХИВ NDA", "NDA ARCHIVE", "保密档案室", Ink);
                        Type(page, 0, .165f, 3.12f, .187f, "Статус доступа", "Access status", "访问状态", Ink);
                        void Status(int index, string ru, string en, string zh, string color)
                        {
                            var state = archiveStates[index] = Node(page, "Clearance", Vector3.zero);
                            Type(state, 0, -.54f, 3.19f, .304f, ru, en, zh, color);
                        }
                        Status(0, "ЗАКРЫТО", "LOCKED", "尚未解锁", "#7D2833");
                        Status(1, "РАЗРЕШЁН", "GRANTED", "允许进入", "#146146");
                        Status(2, "ОТОЗВАН", "REVOKED", "权限已撤销", "#7D2833");
                        Status(3, "ОТКРЫТО", "OPEN", "已开启", "#146146");
                    }
                    else
                    {
                        bool seal = item.position.x < 0;
                        Type(page, 0, .886f, 3.12f, .241f, "АКТ ОТДЕЛА", "SECURITY REPORT", "安全部门报告", Ink);
                        Type(page, 0, .193f, 3.19f, .205f, seal ? "Опечатать архив" : "Передать материалы",
                            seal ? "Seal the archive" : "Submit the evidence", seal ? "封存档案" : "移交材料", Ink);
                        Type(page, 0, -.187f, 3.19f, .174f, seal ? "Ключи у Виктории" : "Во внутренний аудит",
                            seal ? "Keys held by Viktoria" : "For internal audit", seal ? "钥匙交由维多利亚保管" : "交由内部审计", Ink);
                    }
                }
                else if (item.name.StartsWith("F4_VerdictLabel", System.StringComparison.Ordinal))
                {
                    bool seal = item.position.x < 0;
                    var old = item.Find(item.name + "Inscription");
                    if (old) old.gameObject.SetActive(false);
                    var nameplate = Node(item, "Decision", Vector3.zero);
                    nameplate.localScale = Vector3.one * .1f;
                    nameplate.localPosition = Vector3.back * .004f;
                    Type(nameplate, 0, 0, 5.94f, .459f, seal ? "ОПЕЧАТАТЬ АРХИВ" : "ВНУТРЕННИЙ АУДИТ",
                        seal ? "SEAL ARCHIVE" : "INTERNAL AUDIT", seal ? "封存档案" : "内部审计", "#172F35");
                }
                else if (item.name == "f4_contract_lectern" && Mathf.Abs(item.position.z - 13.6f) < .001f &&
                    Replace(item, "Printed agreement", paper))
                {
                    var sheet = Glass(item, new Vector3(.04f, 1.1513f, .021f), "Intake register");
                    sheet.localRotation = Quaternion.Euler(90, 0, 0);
                    const string Ink = "#1D313B";
                    Type(sheet, 0, .971f, 3.41f, .25f, "ПОРЯДОК ПРОВЕРКИ", "AUDIT CHECKLIST", "核查流程", Ink);
                    Plate(sheet, new Vector3(0, .680f, -.001f), 3.412f, .023f, .003f, _trim);
                    Type(sheet, 0, .313f, 3.45f, .214f, "Сверить три журнала", "Compare all three logs", "核对三份日志", Ink);
                    Type(sheet, 0, -.225f, 3.45f, .214f, "Установить причину", "Identify the cause", "查明原因", Ink);
                    Type(sheet, 0, -.761f, 3.45f, .214f, "Закрыть утечку", "Seal the leak", "封堵泄漏", Ink);
                }
                else if (item.name == "f4_contract_lectern" && Mathf.Abs(item.position.z - 12.7f) < .001f &&
                    Replace(item, "Printed agreement", paper))
                {
                    const string Ink = "#1D313B";
                    var page = Glass(item, new Vector3(.04f, 1.1513f, .021f), "Audit finding");
                    page.localRotation = Quaternion.Euler(90, 180, 0);
                    string id = item.position.x < -13 ? "04 / A" : "04 / B";
                    Type(page, -.46f, .999f, 2.37f, .235f, "ВЫВОД АУДИТА", "AUDIT FINDING", "审计结论", Ink);
                    Type(page, 1.303f, .999f, .806f, .187f, id, id, id, Ink);
                    Plate(page, new Vector3(0, .680f, -.001f), 3.412f, .023f, .003f, _trim);
                    if (item.position.x < -13)
                    {
                        Type(page, 0, .212f, 3.444f, .239f, "Кража личных ключей", "Personal key theft", "个人密钥被盗", Ink);
                        Type(page, 0, -.297f, 3.444f, .172f, "Вход от имени сотрудника", "Employee credentials used", "使用员工身份登录", Ink);
                    }
                    else
                    {
                        Type(page, 0, .212f, 3.444f, .239f, "Повтор токена", "Token replay", "令牌重放", Ink);
                        if (AuditFile.Enabled)
                            Type(page, 0, -.297f, 3.444f, .172f, "Один токен, две выдачи", "One token, two pickups", "同一令牌，两次领取", Ink);
                        else
                            Type(page, 0, -.297f, 3.444f, .172f, "Повторный запрос к архиву", "Repeated archive request", "重复请求访问档案", Ink);
                    }
                    Type(page, -1.062f, -.989f, 1.15f, .161f, "Проверка", "Review", "核查", Ink);
                    Plate(page, new Vector3(.667f, -1.068f, -.001f), 1.992f, .012f, .003f, _ink);
                }
            }

            // This monitor belongs to the operator, not to the palm readers.
            // Typeset on the existing curved OLED without flattening its mesh.
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                if (root.name != "Floor4_Architecture") continue;
                var panel = root.transform.Find("SecurityWorkZones/CheckpointOperatorMonitor/OLED assembly");
                if (!panel || !Replace(panel, "Biometric status", dark)) continue;
                var overlay = root.transform.Find("SecurityWorkZones/CheckpointPalmScan");
                if (overlay && overlay.TryGetComponent<Canvas>(out var palm)) palm.enabled = false;
                var monitor = Glass(panel, new Vector3(0, .349f, -.0011f), "Camera circuit");
                var ready = Node(monitor, "Monitoring", Vector3.zero);
                var check = Node(monitor, "Line check", Vector3.zero);
                readouts.Add((ready, check, 32));
                Type(monitor, 0, 1.018f, 7.944f, .357f, "ПОСТ ОХРАНЫ / 04", "SECURITY / 04", "安保 / 04", Steel, true);
                Type(ready, 0, -.023f, 7.957f, .504f, "НАБЛЮДЕНИЕ", "MONITORING", "监控中", null, true);
                Type(check, 0, -.023f, 7.957f, .504f, "ПРОВЕРКА СВЯЗИ", "TESTING LINK", "测试连接", Green, true);
                Type(monitor, 0, -1.061f, 7.894f, .277f, "ЛИНИЯ КАМЕР", "CAMERA LINE", "摄像头线路", Steel, true);
            }
            Update();
        }

        private static bool Replace(Transform item, string prefix, Material surface)
        {
            if (!item.TryGetComponent<MeshRenderer>(out var screen)) return false;
            var slots = screen.sharedMaterials;
            int i = System.Array.FindIndex(slots, m => m && m.name.StartsWith(prefix, System.StringComparison.Ordinal));
            if (i < 0) return false;
            slots[i] = surface;
            screen.sharedMaterials = slots;
            return true;
        }

        // Use the existing Latin atlas and a single run per bay. Stamp
        // all the three-digit shelf addresses into their physical sleeves.
        internal void LabelFiles(List<(Vector3 center, int number)> tickets)
        {
            var roll = new System.Text.StringBuilder();
            foreach (var ticket in tickets) roll.Append(ticket.number.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var label = new GameObject("File indices", typeof(RectTransform)).AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, false);
            label.transform.SetPositionAndRotation(tickets[0].center, Quaternion.Euler(0, 180f, 0));
            label.isOrthographic = false;
            label.font = _latin;
            label.fontSize = .56f;
            label.color = new Color32(33, 54, 60, 255);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.sizeDelta = new Vector2(12f, 3f);
            label.OnPreRenderText += Place;
            label.text = roll.ToString();

            void Place(TMP_TextInfo info)
            {
                if (info.characterCount != tickets.Count * 3) return;
                var verts = info.meshInfo[0].vertices;
                for (int i = 0; i < tickets.Count; ++i)
                {
                    int start = info.characterInfo[3 * i].vertexIndex;
                    var bounds = new Bounds(verts[start], Vector3.zero);
                    for (int j = 1; j < 12; ++j) bounds.Encapsulate(verts[start + j]);
                    float scale = Mathf.Min(.155f / bounds.size.x, .057f / bounds.size.y);
                    Vector3 middle = label.transform.InverseTransformPoint(tickets[i].center);
                    for (int j = 0; j < 12; ++j)
                        verts[start + j] = middle + (verts[start + j] - bounds.center) * scale;
                }
            }
        }

        private static void WrapGlass(TMP_TextInfo text)
        {
            foreach (var mesh in text.meshInfo)
                for (int j = 0; j < mesh.vertexCount; ++j)
                {
                    var v = mesh.vertices[j];
                    v.z = -.005f - .021914f * v.x * v.x;
                    mesh.vertices[j] = v;
                }
        }
    }
}
