using System;
using MazeScape.Gameplay;
using MazeScape.Maze;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MazeScape.AR
{
    internal sealed class RoomMazeHud : MonoBehaviour
    {
        private static readonly Color PanelTint = new(0.035f, 0.08f, 0.12f, 0.96f);
        private static readonly Color ButtonTint = new(0.11f, 0.22f, 0.30f);
        private static readonly Color Accent = new(0.34f, 0.93f, 0.78f);
        private static readonly Color Ink = new(0.92f, 0.97f, 1f);

        private ARRoomGame room;
        private ARPlacementController placement;
        private ARSessionController arSession;
        private RectTransform safe;
        private RectTransform header;
        private RectTransform actions;
        private RectTransform setup;
        private RectTransform run;
        private RectTransform crosshair;
        private Text heading;
        private Text details;
        private Button place;
        private Button undo;
        private Button hint;
        private Button resume;
        private CanvasGroup editControls;
        private Font font;
        private RoomMazeMap map;

        private static readonly string[] DifficultyNames = { "Easy", "Medium", "Hard" };
        private readonly Button[] difficultyButtons = new Button[DifficultyNames.Length];
        private readonly Text[] difficultyLabels = new Text[DifficultyNames.Length];

        internal void Initialize(ARRoomGame game, ARPlacementController controller, ARSessionController session)
        {
            room = game;
            placement = controller;
            arSession = session;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasObject = new GameObject("Maze touch controls", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(600f, 1040f);
            scaler.matchWidthOrHeight = 0.4f;

            if (EventSystem.current == null)
            {
                var events = new GameObject("Maze touch input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(transform, false);
            }

            safe = Rect("Safe area", (RectTransform)canvasObject.transform);
            crosshair = Rect("Aim reticle", (RectTransform)canvasObject.transform);
            crosshair.sizeDelta = new Vector2(30f, 30f);
            Text reticle = MakeText(crosshair, "+", 28, 30, TextAnchor.MiddleCenter);
            reticle.color = Accent;
            Stretch(reticle.rectTransform);

            header = Dock("Maze status", true);
            var status = Row(header, "Status and map");
            status.GetComponent<LayoutElement>().preferredHeight = 132f;
            var labels = Group("Status text", status);
            labels.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var mapRect = Rect("Maze overview", status);
            var mapSize = mapRect.gameObject.AddComponent<LayoutElement>();
            mapSize.minWidth = mapSize.preferredWidth = 128f;
            mapSize.preferredHeight = 128f;
            status.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            map = mapRect.gameObject.AddComponent<RoomMazeMap>();
            map.raycastTarget = false;
            MakeText(labels, "MAZESCAPE AR", 21, 27, TextAnchor.MiddleLeft).color = Accent;
            heading = MakeText(labels, "", 21, 55, TextAnchor.MiddleLeft);
            details = MakeText(labels, "", 18, 38, TextAnchor.MiddleLeft);

            actions = Dock("Maze controls", false);
            setup = Group("Placement controls", actions);
            editControls = setup.gameObject.AddComponent<CanvasGroup>();
            var options = Group("Layout options", setup);
            RectTransform sizes = Row(options, "Passage width");
            AddButton(sizes, "Compact", () => room.SetWidth(0.8f));
            AddButton(sizes, "Standard", () => room.SetWidth(0.95f));
            AddButton(sizes, "Wide", () => room.SetWidth(1.1f));

            RectTransform layout = Row(options, "Layout");
            AddButton(layout, "Rotate left", () => room.Rotate(-15f));
            AddButton(layout, "Rotate right", () => room.Rotate(15f));
            RectTransform obstacles = Row(options, "Obstacle controls");
            AddButton(obstacles, "Mark obstacle", placement.MarkRoomObstacle);
            undo = AddButton(obstacles, "Undo mark", placement.UndoRoomObstacle);
            AddButton(obstacles, "Centre aim", () => placement.AimAt(null));
            RectTransform difficultyRow = Row(setup, "Difficulty");
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                var difficulty = (MazeDifficulty)i;
                difficultyButtons[i] = AddButton(difficultyRow, DifficultyNames[i], () => room.SelectDifficulty(difficulty));
                difficultyLabels[i] = difficultyButtons[i].GetComponentInChildren<Text>();
            }
            RectTransform confirm = Row(setup, "Confirm placement");
            AddButton(confirm, "Layout options", () => options.gameObject.SetActive(!options.gameObject.activeSelf));
            options.gameObject.SetActive(false);
            place = AddButton(confirm, "Place", () => placement.ConfirmPlacement(true), true);
            AddButton(confirm, "Rescan room", arSession.ResetExperience);

            run = Group("Run controls", actions);
            RectTransform runRow = Row(run, "Run");
            hint = AddButton(runRow, "Hint", room.RequestHint, true);
            resume = AddButton(runRow, "Resume", room.Resume, true);
            AddButton(runRow, "Restart", room.Restart);
            RectTransform resetRow = Row(run, "Placement");
            AddButton(resetRow, "Edit maze", () => placement.ClearPlacement(true));
            AddButton(resetRow, "Rescan room", arSession.ResetExperience);
            Refresh();
        }

        internal bool Covers(Vector2 point)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(header, point) ||
                RectTransformUtility.RectangleContainsScreenPoint(actions, point);
        }

        private void Update() => Refresh();

        private void Refresh()
        {
            if (room == null)
                return;

            RectTransform canvas = (RectTransform)safe.parent;
            Rect area = Screen.safeArea;
            var screen = new Vector2(Screen.width, Screen.height);
            safe.anchorMin = area.min / screen;
            safe.anchorMax = area.max / screen;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            float width = Mathf.Clamp(canvas.rect.width * (area.width / screen.x) - 24f, 1f, 580f);
            header.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            actions.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);

            bool placed = placement.Placed;
            map.gameObject.SetActive(placed);
            if (placed) map.Show(room);
            setup.gameObject.SetActive(!placed);
            run.gameObject.SetActive(placed);
            crosshair.gameObject.SetActive(!placed && !placement.Busy);
            Vector2 aim = placement.AimPoint / screen;
            crosshair.anchorMin = crosshair.anchorMax = aim;
            crosshair.anchoredPosition = Vector2.zero;
            bool canEdit = !arSession.Resetting && !placement.Busy;
            editControls.interactable = canEdit;
            place.interactable = canEdit && room.IsTracking && placement.Fits;
            undo.interactable = room.HasManualMarks;
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                var difficulty = (MazeDifficulty)i;
                var button = difficultyButtons[i];
                button.interactable = canEdit && placement.Fits && room.HasDifficulty(difficulty);
                bool selected = placement.Fits && room.SelectedDifficulty == difficulty;
                ColorBlock colors = button.colors;
                Color fill = selected ? Accent : ButtonTint;
                if (colors.normalColor != fill)
                {
                    colors.normalColor = fill;
                    colors.selectedColor = fill;
                    button.colors = colors;
                }
                difficultyLabels[i].color = selected ? PanelTint : Ink;
            }
            if (placed)
            {
                var game = room.Session;
                heading.text = room.RunPrompt;
                details.text = $"{game.Timer.Elapsed:F1}s  ·  {game.Scoring.Score} points  ·  {game.RemainingHints} hints";
                hint.gameObject.SetActive(game.State == GameState.Running);
                hint.interactable = game.RemainingHints > 0;
                resume.gameObject.SetActive(game.State == GameState.TrackingPaused && room.IsTracking);
            }
            else
            {
                heading.text = arSession.Resetting ? "Restarting the scan…" : placement.Feedback ?? "Aim at a clear floor and scan slowly.";
                float widthUsed = room.Preview?.Layout.CellSize ?? room.PassageWidth;
                string widthLabel = widthUsed < room.PassageWidth ? $"{widthUsed:0.00} m passages to fit" : $"{widthUsed:0.00} m passages";
                details.text = $"{widthLabel}  ·  {room.ObstacleStatus}";
            }
        }

        private RectTransform Dock(string name, bool top)
        {
            RectTransform dock = Group(name, safe);
            float edge = top ? 1f : 0f;
            dock.anchorMin = dock.anchorMax = new Vector2(0.5f, edge);
            dock.pivot = new Vector2(0.5f, edge);
            dock.anchoredPosition = new Vector2(0f, top ? -12f : 12f);
            dock.gameObject.AddComponent<Image>().color = PanelTint;
            dock.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(13, 13, 10, 10);
            var fit = dock.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return dock;
        }

        private static RectTransform Group(string name, RectTransform parent)
        {
            RectTransform group = Rect(name, parent);
            var layout = group.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return group;
        }

        private static RectTransform Row(RectTransform parent, string name)
        {
            RectTransform row = Rect(name, parent);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 7f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = true;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
            return row;
        }

        private Button AddButton(RectTransform parent, string title, Action action, bool primary = false)
        {
            RectTransform rect = Rect(title, parent);
            var image = rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = primary ? 52f : 48f;
            ColorBlock colors = button.colors;
            colors.normalColor = primary ? Accent : ButtonTint;
            colors.highlightedColor = Color.Lerp(colors.normalColor, Color.white, 0.18f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Color.Lerp(colors.normalColor, Color.black, 0.32f);
            colors.disabledColor = primary ? new Color(0.38f, 0.54f, 0.51f) :
                Color.Lerp(ButtonTint, Color.black, 0.38f);
            button.colors = colors;

            Text label = MakeText(rect, title, 19, 48f, TextAnchor.MiddleCenter);
            label.color = primary ? PanelTint : Ink;
            Stretch(label.rectTransform);
            return button;
        }

        private Text MakeText(RectTransform parent, string value, int size, float height, TextAnchor alignment)
        {
            RectTransform rect = Rect("Label", parent);
            Text label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.text = value;
            label.fontSize = size;
            label.alignment = alignment;
            label.color = Ink;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            label.raycastTarget = false;
            rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            return label;
        }

        private static RectTransform Rect(string name, RectTransform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)child.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
