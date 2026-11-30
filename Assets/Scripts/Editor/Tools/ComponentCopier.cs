/*
 *
 * AI-Generated Code
 *
 */

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Assets.Scripts.Editor.Tools
{
    public class SmartComponentCopier : EditorWindow
    {
        private GameObject _source;
        private GameObject _target;
        private bool _includeChildren;

        [MenuItem("Tools/Smart Copy Components")]
        public static void ShowWindow()
        {
            GetWindow<SmartComponentCopier>("Smart Component Copier");
        }

        private void OnGUI()
        {
            GUILayout.Label("Copy Components with Override Awareness", EditorStyles.boldLabel);

            _source = (GameObject)EditorGUILayout.ObjectField("Source GameObject", _source, typeof(GameObject), true);
            _target = (GameObject)EditorGUILayout.ObjectField("Target GameObject", _target, typeof(GameObject), true);
            _includeChildren = EditorGUILayout.Toggle("Include Children", _includeChildren);

            if (GUILayout.Button("Copy Components"))
            {
                if (_source == null || _target == null)
                {
                    Debug.LogError("Source and Target must be assigned.");
                    return;
                }

                var copies = new List<(Component Source, GameObject Target, Component Existing, int Occurrence)>();
                PlanCopies(_source, _target, _includeChildren, copies);
                if (copies.Count == 0)
                {
                    return;
                }

                Undo.RegisterFullObjectHierarchyUndo(_target, "Smart Copy Components");
                foreach (var copy in copies)
                {
                    Component target = copy.Existing;
                    if (target == null)
                    {
                        // An earlier paste may have created a component required by its source type.
                        target = FindComponentOccurrence(copy.Target.GetComponents<Component>(), copy.Source.GetType(), copy.Occurrence);
                    }

                    if (target != null)
                    {
                        CopySerializedValues(copy.Source, target);
                    }
                    else if (!ComponentUtility.CopyComponent(copy.Source) || !ComponentUtility.PasteComponentAsNew(copy.Target))
                    {
                        Debug.LogWarning($"Could not copy {copy.Source.GetType().Name} to '{copy.Target.name}'.", copy.Target);
                    }
                }
            }
        }

        private static void PlanCopies(
            GameObject from,
            GameObject to,
            bool recursive,
            List<(Component Source, GameObject Target, Component Existing, int Occurrence)> copies)
        {
            Component[] destinationComponents = to.GetComponents<Component>();
            var sourceOccurrences = new Dictionary<Type, int>();
            foreach (Component source in from.GetComponents<Component>())
            {
                if (source == null || source is Transform)
                {
                    continue;
                }

                Type type = source.GetType();
                sourceOccurrences.TryGetValue(type, out int occurrence);
                sourceOccurrences[type] = occurrence + 1;
                Component target = FindComponentOccurrence(destinationComponents, type, occurrence);
                copies.Add((source, to, target, occurrence));
            }

            if (!recursive)
            {
                return;
            }

            Dictionary<string, Transform> sourceChildren = GetChildMatches(from.transform);
            Dictionary<string, Transform> targetChildren = GetChildMatches(to.transform);
            foreach (var child in sourceChildren)
            {
                if (!targetChildren.TryGetValue(child.Key, out Transform target))
                {
                    continue;
                }

                if (child.Value == null || target == null)
                {
                    Debug.LogWarning($"Skipped child '{child.Key}' between '{from.name}' and '{to.name}' because its name is repeated among siblings.", to);
                    continue;
                }

                PlanCopies(child.Value.gameObject, target.gameObject, true, copies);
            }
        }

        private static Dictionary<string, Transform> GetChildMatches(Transform parent)
        {
            var children = new Dictionary<string, Transform>(StringComparer.Ordinal);
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (!children.TryAdd(child.name, child))
                {
                    children[child.name] = null;
                }
            }

            return children;
        }

        private static Component FindComponentOccurrence(Component[] components, Type type, int occurrence)
        {
            foreach (Component component in components)
            {
                if (component == null || component.GetType() != type)
                {
                    continue;
                }

                if (occurrence-- == 0)
                {
                    return component;
                }
            }

            return null;
        }

        private static void CopySerializedValues(Component source, Component target)
        {
            SerializedObject srcObject = new SerializedObject(source);
            SerializedObject dstObject = new SerializedObject(target);

            SerializedProperty prop = srcObject.GetIterator();
            if (prop.NextVisible(true))
            {
                do
                {
                    if (prop.name == "m_Script")
                    {
                        continue;
                    }

                    SerializedProperty dstProp = dstObject.FindProperty(prop.name);
                    if (dstProp != null)
                    {
                        dstProp.serializedObject.CopyFromSerializedProperty(prop);
                    }
                }
                while (prop.NextVisible(false));
            }

            dstObject.ApplyModifiedProperties();
        }
    }
}
