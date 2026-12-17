using KSerialization;
using UnityEngine;
using FrostHearth.Config;
using FrostHearth.Core;
using FrostHearth.Strings;

namespace FrostHearth.Buildings
{
    /// <summary>
    /// Updates LightShapePreview direction live as the player presses O (R360) while placing a Searchlight blueprint.
    /// Runs ONLY on the active blueprint preview ghost — never on built buildings.
    /// </summary>
    public sealed class SearchlightPreviewRotator : KMonoBehaviour
    {
        [MyCmpGet] private Rotatable rotatable;
        [MyCmpGet] private LightShapePreview preview;

        private Orientation lastOrientation = (Orientation)(-1);

        private void Update()
        {
            if (rotatable == null || preview == null)
                return;

            Orientation cur = rotatable.GetOrientation();
            if (cur != lastOrientation)
            {
                lastOrientation = cur;
                preview.direction = SearchlightController.OrientationToDirection(cur);
            }
        }
    }

    /// <summary>
    /// Event-driven directional Quad Searchlight controller (Width = 4, Range = 10/20/30/40).
    /// Zero per-tick Sim200ms/Sim1000ms overhead — only refreshes Light2D on power/logic/aim changes.
    /// </summary>
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class SearchlightController : KMonoBehaviour, FewOptionSideScreen.IFewOptionSideScreen
    {
        private static readonly Tag DirUpTag = new Tag("FrostHearth_Dir_Up");
        private static readonly Tag DirRightTag = new Tag("FrostHearth_Dir_Right");
        private static readonly Tag DirDownTag = new Tag("FrostHearth_Dir_Down");
        private static readonly Tag DirLeftTag = new Tag("FrostHearth_Dir_Left");

        [MyCmpReq] private Operational operational;
        [MyCmpReq] private Light2D light2D;
        [MyCmpGet] private Rotatable rotatable;
        [MyCmpGet] private KBatchedAnimController kbac;

        public int BaseRange = 10;
        public int BeamWidth = 4;
        public int BeamLux = 1800;
        public float BeamFalloff = 0.10f;
        public Color BeamColor = new Color(1.0f, 0.96f, 0.84f, 1.0f);
        public Color FixtureTint = Color.white;

        [Serialize] private int savedDirection = -1;

        private DiscreteShadowCaster.Direction currentDirection = DiscreteShadowCaster.Direction.North;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe((int)GameHashes.OperationalChanged, OnOperationalChanged);
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
        }

        protected override void OnSpawn()
        {
            base.OnSpawn();
            IceMelterHelper.ApplyTintSafe(kbac, FixtureTint);

            if (savedDirection >= 0 && savedDirection <= 3)
            {
                currentDirection = (DiscreteShadowCaster.Direction)savedDirection;
            }
            else
            {
                Orientation orient = rotatable != null ? rotatable.GetOrientation() : Orientation.Neutral;
                currentDirection = OrientationToDirection(orient);
                savedDirection = (int)currentDirection;
            }

            ApplyBeamState(forceRefresh: true);
        }

        private void OnOperationalChanged(object _)
        {
            ApplyBeamState(forceRefresh: false);
        }

        private void OnCopySettings(object data)
        {
            if (data is GameObject sourceGo)
            {
                var other = sourceGo.GetComponent<SearchlightController>();
                if (other != null)
                {
                    SetDirection(other.currentDirection);
                }
            }
        }

        public void SetDirection(DiscreteShadowCaster.Direction dir)
        {
            if (currentDirection == dir && savedDirection == (int)dir)
                return;

            currentDirection = dir;
            savedDirection = (int)dir;
            ApplyBeamState(forceRefresh: true);
        }

        private void ApplyBeamState(bool forceRefresh)
        {
            bool active = operational != null && operational.IsOperational;
            if (operational != null)
                operational.SetActive(active);

            if (kbac != null)
                IceMelterHelper.PlayAnimSafe(kbac, active, "on", "off");

            if (light2D == null)
                return;

            if (!active)
            {
                if (light2D.enabled)
                    light2D.enabled = false;
                return;
            }

            int range = Mathf.Clamp(BaseRange + FrostHearthOptions.Instance.LightRangeBonus, 4, 48);
            bool changed = forceRefresh
                || !light2D.enabled
                || light2D.LightDirection != currentDirection
                || Mathf.RoundToInt(light2D.Range) != range
                || light2D.Width != BeamWidth;

            light2D.shape = LightShape.Quad;
            light2D.Width = BeamWidth;
            light2D.Range = range;
            light2D.Lux = BeamLux;
            light2D.FalloffRate = BeamFalloff;
            light2D.LightDirection = currentDirection;
            light2D.Direction = DiscreteShadowCaster.DirectionToVector(currentDirection);
            light2D.Color = BeamColor;
            light2D.Offset = Vector2.zero;
            light2D.drawOverlay = true;
            light2D.enabled = true;

            if (changed)
            {
                light2D.FullRefresh();
            }
        }

        public static DiscreteShadowCaster.Direction OrientationToDirection(Orientation orientation)
        {
            // Custom fh_searchlight_t1..t4 sprites point straight UP (North) at Neutral orientation
            switch (orientation)
            {
                case Orientation.R90: return DiscreteShadowCaster.Direction.East;
                case Orientation.R180: return DiscreteShadowCaster.Direction.South;
                case Orientation.R270: return DiscreteShadowCaster.Direction.West;
                default: return DiscreteShadowCaster.Direction.North;
            }
        }

        // --- FewOptionSideScreen.IFewOptionSideScreen (4-way Aim Direction Picker) ---

        public FewOptionSideScreen.IFewOptionSideScreen.Option[] GetOptions()
        {
            var icon = Def.GetUISprite(gameObject);
            return new[]
            {
                new FewOptionSideScreen.IFewOptionSideScreen.Option(DirUpTag, FrostHearthStrings.UI_TEXT.DIR_UP, icon, FrostHearthStrings.UI_TEXT.DIR_UP_TOOLTIP),
                new FewOptionSideScreen.IFewOptionSideScreen.Option(DirRightTag, FrostHearthStrings.UI_TEXT.DIR_RIGHT, icon, FrostHearthStrings.UI_TEXT.DIR_RIGHT_TOOLTIP),
                new FewOptionSideScreen.IFewOptionSideScreen.Option(DirDownTag, FrostHearthStrings.UI_TEXT.DIR_DOWN, icon, FrostHearthStrings.UI_TEXT.DIR_DOWN_TOOLTIP),
                new FewOptionSideScreen.IFewOptionSideScreen.Option(DirLeftTag, FrostHearthStrings.UI_TEXT.DIR_LEFT, icon, FrostHearthStrings.UI_TEXT.DIR_LEFT_TOOLTIP)
            };
        }

        public void OnOptionSelected(FewOptionSideScreen.IFewOptionSideScreen.Option option)
        {
            if (option.tag == DirUpTag) SetDirection(DiscreteShadowCaster.Direction.North);
            else if (option.tag == DirRightTag) SetDirection(DiscreteShadowCaster.Direction.East);
            else if (option.tag == DirDownTag) SetDirection(DiscreteShadowCaster.Direction.South);
            else if (option.tag == DirLeftTag) SetDirection(DiscreteShadowCaster.Direction.West);
        }

        public Tag GetSelectedOption()
        {
            switch (currentDirection)
            {
                case DiscreteShadowCaster.Direction.North: return DirUpTag;
                case DiscreteShadowCaster.Direction.East: return DirRightTag;
                case DiscreteShadowCaster.Direction.West: return DirLeftTag;
                default: return DirDownTag;
            }
        }
    }
}
