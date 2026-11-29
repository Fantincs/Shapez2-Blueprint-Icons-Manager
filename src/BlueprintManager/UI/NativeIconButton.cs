using System.Collections.Generic;
using Core.Dependency;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using ILogger = Core.Logging.ILogger;
using Object = UnityEngine.Object;

namespace BlueprintManager.UI
{
    /// <summary>Finds and clones the game's plain square icon button (shared by the P0 buttons and the P2 tabs).</summary>
    internal static class NativeIconButton
    {
        private static readonly HashSet<string> PlainButtonChildren =
            new HashSet<string> { "BaseBg", "Highlight", "HoverBg", "ActiveBg", "Icon", "HUDBadge" };

        private static HUDIconButton _cachedTemplate;

        /// <summary>
        /// Finds a plain icon button: only the standard children of the native square button
        /// (as seen on the icon chooser's "+" button), so no extra panel or label comes along.
        /// Prefers an un-instantiated prefab asset so no runtime state is copied.
        /// </summary>
        public static HUDIconButton FindTemplate(ILogger logger)
        {
            if (_cachedTemplate != null)
            {
                return _cachedTemplate;
            }

            HUDIconButton sceneFallback = null;
            var rejected = new List<string>();
            foreach (HUDIconButton candidate in Resources.FindObjectsOfTypeAll<HUDIconButton>())
            {
                if (candidate == null)
                {
                    continue;
                }

                if (!IsPlain(candidate.transform))
                {
                    rejected.Add(candidate.name);
                    continue;
                }

                if (!candidate.gameObject.scene.IsValid())
                {
                    logger.Debug?.Log($"Using icon button template '{candidate.name}' (prefab asset).");
                    return _cachedTemplate = candidate;
                }

                sceneFallback = sceneFallback ?? candidate;
            }

            if (sceneFallback != null)
            {
                // Scene instances can be destroyed with their dialog: not cached.
                logger.Debug?.Log($"Using icon button template '{sceneFallback.name}' (scene instance).");
            }
            else
            {
                logger.Warning?.Log($"No plain icon button template found. Rejected: {string.Join(", ", rejected)}");
            }

            return sceneFallback;
        }

        public static HUDIconButton Clone(HUDIconButton template, Transform parent, string name, float size, IDependencyResolver resolver)
        {
            GameObject clone = Object.Instantiate(template.gameObject, parent, false);
            clone.name = name;
            clone.SetActive(true);
            ((RectTransform)clone.transform).sizeDelta = new Vector2(size, size);

            var button = clone.GetComponent<HUDIconButton>();
            DisablePersistentListeners(clone.GetComponent<Button>()?.onClick);

            // Injecting the root also constructs its child components (e.g. HUDBadge); injecting those again throws.
            resolver.Inject(button);
            return button;
        }

#pragma warning disable CS0618 // GameResources / Globals.Resources are marked obsolete by the game, but are the only source of its icons.
        /// <summary>The game's icon sprites; prefers the injected resources, <c>Globals.Resources</c> only as a fallback.</summary>
        public static GameIcons GameIcons(IDependencyResolver resolver)
        {
            return (resolver.TryResolve(out GameResources resources) ? resources : Globals.Resources).Icons;
        }
#pragma warning restore CS0618

        private static bool IsPlain(Transform button)
        {
            if (button.Find("BaseBg") == null || button.Find("HoverBg") == null || button.Find("Icon") == null)
            {
                return false;
            }

            for (int i = 0; i < button.childCount; i++)
            {
                if (!PlainButtonChildren.Contains(button.GetChild(i).name))
                {
                    return false;
                }
            }

            return true;
        }

        private static void DisablePersistentListeners(UnityEventBase unityEvent)
        {
            if (unityEvent == null)
            {
                return;
            }

            for (int i = 0; i < unityEvent.GetPersistentEventCount(); i++)
            {
                unityEvent.SetPersistentListenerState(i, UnityEventCallState.Off);
            }
        }
    }
}
