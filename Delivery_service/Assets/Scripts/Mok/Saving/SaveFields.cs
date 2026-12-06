using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DeliveryService.Mok.Saving
{
    // 명시적으로 선택한 순수 데이터 필드만 저장한다. Unity 인스턴스 ID/코루틴은 저장하지 않는다.
    public static class SaveFields
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        [Serializable] public sealed class Box<T> { public T value; }
        public static FieldInfo Field(object target, string name) => target.GetType().GetField(name, Flags) ?? target.GetType().GetField("<" + name + ">k__BackingField", Flags) ?? throw new MissingFieldException(target.GetType().Name, name);
        public static T Get<T>(object target, string name) => (T)Field(target, name).GetValue(target);
        public static void Set(object target, string name, object value) => Field(target, name).SetValue(target, value);
        public static void Call(object target, string name) => target.GetType().GetMethod(name, Flags)?.Invoke(target, null);
        public static string Path(Transform t) => t.parent ? Path(t.parent) + "/" + t.name : t.name;
        public static T Find<T>(string path) where T : Component => Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => Path(x.transform) == path);
        public static void Capture(SaveData data, Component target, params string[] names)
        {
            if (!target) return;
            var entry = new SavedFields { type = target.GetType().FullName, path = Path(target.transform) };
            foreach (string name in names)
            {
                var field = Field(target, name);
                var box = Activator.CreateInstance(typeof(Box<>).MakeGenericType(field.FieldType));
                box.GetType().GetField("value").SetValue(box, field.GetValue(target));
                entry.fields.Add(new SavedField { name = name, json = JsonUtility.ToJson(box) });
            }
            data.systems.Add(entry);
        }
        public static void Restore(SaveData data)
        {
            var components = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var entry in data.systems)
            {
                var target = components.FirstOrDefault(c => c && c.GetType().FullName == entry.type && Path(c.transform) == entry.path);
                // Persistent managers may originate in a different scene on a fresh launch.
                // Only resolve by type when it is unambiguous; scene objects still use their path.
                if (!target)
                {
                    var matches = components.Where(c => c && c.GetType().FullName == entry.type).ToArray();
                    if (matches.Length == 1) target = matches[0];
                }
                if (!target) throw new InvalidOperationException("저장 구성요소를 찾을 수 없습니다: " + entry.type);
                foreach (var saved in entry.fields)
                {
                    var field = Field(target, saved.name);
                    var type = typeof(Box<>).MakeGenericType(field.FieldType);
                    object value = type.GetField("value").GetValue(JsonUtility.FromJson(saved.json, type));
                    if (field.IsInitOnly && field.GetValue(target) is IList list)
                    {
                        if (list.IsFixedSize) { var source = (IList)value; for (int i = 0; i < list.Count; i++) list[i] = source[i]; }
                        else { list.Clear(); foreach (var item in (IEnumerable)value) list.Add(item); }
                    }
                    else field.SetValue(target, value);
                }
            }
        }
    }
}
