using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace CurveLevel.EditorTools
{
    /// <summary>
    /// Sets the Game view to a fixed resolution (adds it to the size list once), so play-mode screenshots show the real
    /// phone layout: Tools > Curve Level > Game View > iPhone Portrait (1170 x 2532). Uses the editor's internal size list.
    /// </summary>
    public static class CurveGameView
    {
        [MenuItem("Tools/Curve Level/Game View/iPhone Portrait 1170x2532")]
        static void Phone() => Set(1170, 2532, "Curve iPhone");

        [MenuItem("Tools/Curve Level/Game View/iPad Portrait 1640x2360")]
        static void Pad() => Set(1640, 2360, "Curve iPad");

        public static bool Set(int w, int h, string label)
        {
            try
            {
                Assembly asm = typeof(Editor).Assembly;
                Type sizesType = asm.GetType("UnityEditor.GameViewSizes");
                Type single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                object sizes = single.GetProperty("instance").GetValue(null);
                object groupType = sizesType.GetProperty("currentGroupType").GetValue(sizes);
                object group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                Type groupT = group.GetType();
                int count = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null);
                int index = -1;
                for (int i = 0; i < count; i++)
                {
                    object size = groupT.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                    Type st = size.GetType();
                    if ((int)st.GetProperty("width").GetValue(size) == w && (int)st.GetProperty("height").GetValue(size) == h) { index = i; break; }
                }
                if (index < 0)
                {
                    Type sizeType = asm.GetType("UnityEditor.GameViewSize");
                    Type kind = asm.GetType("UnityEditor.GameViewSizeType");
                    object fixedRes = Enum.Parse(kind, "FixedResolution");
                    object size = Activator.CreateInstance(sizeType, fixedRes, w, h, label);
                    groupT.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    index = (int)groupT.GetMethod("GetTotalCount").Invoke(group, null) - 1;
                }
                Type gv = asm.GetType("UnityEditor.GameView");
                EditorWindow win = EditorWindow.GetWindow(gv, false, null, false);
                PropertyInfo sel = gv.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (sel != null) sel.SetValue(win, index);
                else gv.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(win, new object[] { index, null });
                win.Repaint();
                Debug.Log($"[CurveGameView] Game view {w}x{h} (size #{index})");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[CurveGameView] could not set the Game view size: " + e.Message);
                return false;
            }
        }
    }
}
