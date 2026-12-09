using System.Collections.Generic;
using System.Linq;
using System.Text;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AquariumCiv.View
{
    /// <summary>#774 (card B, 2026-11-26): the tabs are named for what they hold.</summary>
    public enum CardTab { Family, Friends, Story }

    /// <summary>
    /// Notables in the view (#39; game definition §4, first-session §5 "Person card", notable-roles §6). Added to the box at
    /// start-up (like <see cref="GlassVoice"/>):
    /// <list type="bullet">
    /// <item><b>Tap a person.</b> A tap on a notable's doll (<see cref="WorldTap"/>, called by <see cref="GlassVoice"/> before
    /// it hears a knock) opens their card and flies the camera so they stand above it. A tap on the world with a card open
    /// closes it. A tap that hits nobody is still the Keeper's knock.</item>
    /// <item><b>The person card</b> (<see cref="SimCore.PersonCardOf"/>, spec §4, board 3.4): a <see cref="GlassSheet"/> at 30 % of the
    /// screen, the person in view above it and kept there while they walk. Portrait, name, Pin and Close in one row, the subtitle
    /// on its own row, then (#774, card B) Family, Friends and Story, the first two with counts. Family: the partner with their one line,
    /// then parents, children and siblings as faces (a tap opens that person's card), the dead greyed with a stone, and a link to the
    /// family's tree in the book. Friends: each relation with its tag and one line together, with "Show me" (<see cref="ShowMeDirector"/>).
    /// Story: their words, roles and relics, then one timeline where Recent and Best were (a star marks the most told). The dead get a
    /// memorial (when, how old, why they are a legend, who remembers them) on top of Family, and no Pin.</item>
    /// <item><b>Relationships visible.</b> While a card is open, light arcs run from the person's doll to the dolls of their
    /// ties (<see cref="SimCore.RelationshipGraph"/>), each kind with its own line and mark, its label over the far end and off
    /// the name tag: at most <see cref="MaxLines"/>, strongest first. They clear when the card closes.</item>
    /// <item><b>The pin.</b> One pinned notable (<see cref="SimCore.Pin"/>): a gold name tag follows their doll; the HUD's pin
    /// chip shows their name and opens their card. Saved with the box (<see cref="SimState.pinnedNotableId"/>).</item>
    /// </list>
    /// The card closes itself when the world isn't the player's to touch (a HUD sheet, camera mode, shape mode, a moment, the
    /// time-lapse, the last moment). Debug: static <c>Debug*</c> methods (the debug panel).
    /// <para><b>The crowd (#148, board S34Acting).</b> A tap on a crowd doll opens a small sheet of its own: first name, job and what
    /// they're doing now (<see cref="SimCore.CrowdCardOf"/>), no stories, family or pin. <see cref="IsOpen"/> stays the notables' card;
    /// <see cref="AnyOpen"/> is either.</para>
    /// </summary>
    [DefaultExecutionOrder(100)]
    public partial class PersonCardView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static PersonCardView Instance { get; private set; }

        /// <summary>How close to a doll (panel units, 1080 wide) a tap must land to pick it: about half a 48 dp target.</summary>
        public const float PickRadius = 64f;
        /// <summary>#188: on a doll means within this share of its height on screen, and at least <see cref="TightMin"/> panel units.</summary>
        public const float TightShare = 0.33f, TightMin = 14f;
        /// <summary>Relationship lines drawn at most (never clutter).</summary>
        public const int MaxLines = 6;
        /// <summary>Where the person stands on screen after the fly-to (fraction of the height from the bottom): above the card.</summary>
        public const float CardAnchorY = 0.6f;
        /// <summary>The card's height (share of the screen): the sheet's 30 %, so the box stays in view (spec §2).</summary>
        public const float CardMaxShare = 0.3f;
        /// <summary>A person this close to the card's top edge (panel px) has walked under it, and the camera moves.</summary>
        public const float KeepClear = 40f;

        public int OpenId { get; private set; } = -1;
        public bool IsOpen => OpenId >= 0;
        public PersonCard Card { get; private set; }
        public CardTab Tab { get; private set; }
        /// <summary>#774: the Story tab (Recent and Best are one timeline there).</summary>
        public bool ShowingStory => Tab == CardTab.Story;
        /// <summary>Lines drawn last frame, and to whom (tests).</summary>
        public int LinesDrawn => drawn.Count;
        public IReadOnlyList<int> LinesTo => drawnTo;
        /// <summary>The pin tag is on screen, and where (screen pixels, y up; tests).</summary>
        public bool PinTagShown { get; private set; }
        public Vector2 PinTagScreen { get; private set; }
        /// <summary>#606: how far (panel px, up is positive) the pin tag sits above its head spot to keep clear of a speech mark or bubble; and where it is heading.</summary>
        public float PinLift { get; private set; }
        public float PinLiftTarget { get; private set; }
        /// <summary>The pin tag's box now (panel px, y down; tests).</summary>
        public Rect PinTagRect => new(pinTag.style.left.value.value - Sized(pinTag.resolvedStyle.width, 160f) * 0.5f, pinTag.style.top.value.value - Sized(pinTag.resolvedStyle.height, 72f), Sized(pinTag.resolvedStyle.width, 160f), Sized(pinTag.resolvedStyle.height, 72f));
        float pinLiftVel;
        readonly List<Rect> blockers = new();
        readonly List<ChatterView.ScreenMark> marksTmp = new();
        /// <summary>The pin tag settles to its target in about this many seconds (smooth, no jitter).</summary>
        const float PinLiftSeconds = 0.14f;
        /// <summary>Clear space kept between the lifted pin and what it clears (panel px).</summary>
        const float PinGap = 10f;
        public VisualElement CardRoot => cardRoot;
        /// <summary>#148: the crowd person whose small card is open (-1 = none), and that card.</summary>
        public int CrowdIndex { get; private set; } = -1;
        public bool CrowdOpen => CrowdIndex >= 0;
        public CrowdCard Crowd { get; private set; }
        /// <summary>A card is up, of either kind.</summary>
        public bool AnyOpen => IsOpen || CrowdOpen;

        PersonRef Who => IsOpen ? PersonRef.Notable(OpenId) : CrowdOpen ? PersonRef.Crowd(CrowdIndex) : PersonRef.None;
        GlassSheet ShownSheet => CrowdOpen ? crowdSheet : sheet;

        GameObject overlayGo, cardGo;
        VisualElement overlayRoot, linesLayer, cardRoot;
        GlassSheet sheet, crowdSheet;
        GlassPortrait crowdPortrait;
        Label crowdName, crowdJob, crowdDoing;
        readonly List<PersonRef> shownCrowd = new();
        GlassTag pinTag, nameTag;
        ScrollView body;
        GlassScroll bodyScroll; // #945: fills its room while renaming (GlassScroll.Fill), whole rows otherwise
        GlassPortrait portrait;
        GlassTabs tabs;
        readonly Label[] tabCounts = new Label[2];
        Label title, subtitle;
        GlassButton pinButton;
        readonly List<GlassTag> tieLabels = new();
        readonly List<(Vector2 a, Vector2 c, Vector2 b, TieKind kind)> drawn = new();
        readonly List<int> drawnTo = new();
        readonly List<Vector4> placed = new();
        readonly List<int> shown = new();
        List<RelEdge> edges = new();
        string sig = "";
        float nextRefresh;
        bool showMeFromCard;
        Rect lastSafe;
        Vector2Int lastScreen;
        string chipText;
        int chipId = -2;
        int chipFlownId = -1;
        Vector3 chipFlownTo, lastFlight;
        const float ChipStillThere = 0.1f;
        bool flownForCard;
        float nextKeep;
        static readonly CustomStyleProperty<Color> LineProp = new("--tie-line"), InnerProp = new("--tie-inner"), UnderProp = new("--tie-under");
        Color lineCol = Color.white, innerCol = Color.green, underCol = new(0f, 0f, 0f, 0.35f);

        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : SimLayoutSource.Find()?.Sim;
        static BoxCamera Cam => Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : FindAnyObjectByType<BoxCamera>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            var b = FindAnyObjectByType<BoxView>();
            if (b != null && b.GetComponent<PersonCardView>() == null) b.gameObject.AddComponent<PersonCardView>();
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            UiInput.Add(IsOverCard);
        }

        void OnDisable()
        {
            if (Instance != this) return;
            Instance = null;
            UiInput.Remove(IsOverCard);
            if (GameHud.Instance != null) { GameHud.Instance.SetPinChip(null, null); GameHud.Instance.SetOutsideSheet(null); }
            if (overlayGo != null) Destroy(overlayGo);
            if (cardGo != null) Destroy(cardGo);
            if (markGo != null) Destroy(markGo);
            if (markMesh != null) Destroy(markMesh);
        }

        bool IsOverCard(Vector2 screenPos) => (AnyOpen || BuildingOpen) && cardRoot != null && GameUiPanel.Over(cardRoot, screenPos);

        // ================================================================== the API

        /// <summary>A short tap reached the world at <paramref name="screenPos"/> (pixels, y up). One thing wins (#188, #160): a doll the finger
        /// is really on; then, with no card up, mess (the hint is what that tap says, see <see cref="CareView"/>); then the building under the
        /// finger; then a doll near it on open ground (the generous <see cref="PickRadius"/>). An open card closes rather than opens a building.
        /// True if the tap was used (no knock).</summary>
        public bool WorldTap(Vector2 screenPos)
        {
            if (OpenWho(PickDoll(screenPos))) return true;
            bool cardUp = AnyOpen || BuildingOpen;
            bool onMess = CareView.Instance != null && CareView.Instance.MessSaysSo(screenPos);
            if (!cardUp && onMess) { CareView.Instance.AnswerMessTap(); return true; }
            int building = PickBuilding(screenPos);
            if (building < 0 && !onMess && !cardUp && PickStatue(screenPos) is int founder && founder >= 0) { Open(founder, true); return true; } // #776: the founder's statue opens their card
            if (building < 0 && !onMess && OpenWho(PickPerson(screenPos))) return true; // tester run 9: mess under the finger beats a doll merely near it
            if (IsOpen) { Close(); return true; }
            if (CrowdOpen) { CloseCrowd(); return true; }
            if (BuildingOpen) { CloseBuilding(); return true; }
            return building >= 0 && OpenBuilding(building); // the rest of the world is a knock
        }

        bool OpenWho(PersonRef who)
        {
            if (who.IsNotable) { Open(who.notableId, true); return true; }
            if (who.IsCrowd) { OpenCrowd(who.crowdIndex, true); return true; }
            return false;
        }

        /// <summary>The person whose doll is under a screen point (nearest within <see cref="PickRadius"/>, a notable on a tie),
        /// or <see cref="PersonRef.None"/>.</summary>
        public PersonRef PickPerson(Vector2 screenPos)
        {
            var who = PersonRef.None;
            var pv = PeopleView.Find();
            var cam = Camera.main;
            if (pv == null || cam == null || Sim == null) return who;
            float bestD = PickRadius * Screen.width / GameUiPanel.ReferenceWidth;
            pv.NotablesShown(shown);
            foreach (int id in shown)
            {
                float d = DollDistance(pv, cam, PersonRef.Notable(id), screenPos);
                if (d < bestD && !Unseen(pv, cam, PersonRef.Notable(id))) { bestD = d; who = PersonRef.Notable(id); } // tester run 8: past the lot's box, the eaves still hide them
            }
            pv.CrowdShown(shownCrowd);
            foreach (var c in shownCrowd)
            {
                float d = DollDistance(pv, cam, c, screenPos);
                if (d < bestD && !Unseen(pv, cam, c)) { bestD = d; who = c; }
            }
            return who;
        }

        /// <summary>#188: the person whose doll the finger is really on or right next to (tighter than <see cref="PickRadius"/>, which covers
        /// most of a small town at default zoom), or <see cref="PersonRef.None"/>. The reach follows the doll's size on screen.</summary>
        public PersonRef PickDoll(Vector2 screenPos)
        {
            var who = PersonRef.None;
            var pv = PeopleView.Find();
            var cam = Camera.main;
            if (pv == null || cam == null || Sim == null) return who;
            float best = float.MaxValue;
            void Try(PersonRef p)
            {
                float d = DollDistance(pv, cam, p, screenPos);
                if (d >= TightReach(pv, cam, p) || d >= best || Unseen(pv, cam, p)) return;
                best = d;
                who = p;
            }
            pv.NotablesShown(shown);
            foreach (int id in shown) Try(PersonRef.Notable(id));
            pv.CrowdShown(shownCrowd);
            foreach (var c in shownCrowd) Try(c);
            return who;
        }

        /// <summary>How near a doll counts as on it, in pixels: <see cref="TightShare"/> of its height on screen, at least <see cref="TightMin"/>
        /// panel units so a far doll can still be hit, and never past <see cref="PickRadius"/>.</summary>
        static float TightReach(PeopleView pv, Camera cam, PersonRef who)
        {
            float scale = Screen.width / GameUiPanel.ReferenceWidth;
            if (!pv.TryGetDollTop(who, out var top) || !pv.TryGetDollFeet(who, out var feet)) return 0f;
            float tall = (((Vector2)cam.WorldToScreenPoint(top)) - (Vector2)cam.WorldToScreenPoint(feet)).magnitude;
            return Mathf.Clamp(tall * TightShare, TightMin * scale, PickRadius * scale);
        }

        /// <summary>Debug: how far a point is from a doll, against its reach.</summary>
        public string DebugDollReach(PersonRef who, Vector2 screenPos)
        {
            var pv = PeopleView.Find();
            return pv == null ? "" : $"d {DollDistance(pv, Camera.main, who, screenPos):0} reach {TightReach(pv, Camera.main, who):0}";
        }

        /// <summary>How far a screen point is from a doll, feet to head, in pixels.</summary>
        static float DollDistance(PeopleView pv, Camera cam, PersonRef who, Vector2 screenPos)
        {
            if (!pv.TryGetDollTop(who, out var top) || !pv.TryGetDollFeet(who, out var feet)) return float.MaxValue;
            var a = cam.WorldToScreenPoint(feet);
            var b = cam.WorldToScreenPoint(top);
            return a.z <= 0f || b.z <= 0f ? float.MaxValue : SegmentDistance(screenPos, a, b);
        }

        /// <summary>The notable whose doll is under a screen point (nearest within <see cref="PickRadius"/>), or -1.</summary>
        public int Pick(Vector2 screenPos)
        {
            var pv = PeopleView.Find();
            var cam = Camera.main;
            var sim = Sim;
            if (pv == null || cam == null || sim == null) return -1;
            pv.NotablesShown(shown);
            float r = PickRadius * Screen.width / GameUiPanel.ReferenceWidth;
            int best = -1;
            float bestD = r;
            foreach (int id in shown)
            {
                float d = DollDistance(pv, cam, PersonRef.Notable(id), screenPos);
                if (d < bestD) { bestD = d; best = id; }
            }
            return best;
        }

        static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>Open a notable's card (living or dead). <paramref name="fly"/>: the camera brings their doll above the card.
        /// <paramref name="logOpen"/> false: the caller logs it (the chronicle card it was opened from).</summary>
        public bool Open(int notableId, bool fly = true, bool logOpen = true)
        {
            var sim = Sim;
            var card = sim?.PersonCardOf(notableId);
            if (card == null) return false;
            EnsureUi();
            CloseCrowd(false);
            CloseBuilding(false); // one card at a time (tester run 10)
            var hud = GameHud.Instance;
            if (hud != null) { hud.CloseSheet(); hud.SetCleanMode(false); }
            if (OpenId != notableId) { RenameReset(); Tab = CardTab.Family; if (body != null) body.scrollOffset = Vector2.zero; if (logOpen) GameClock.Tel.CardOpened("person", notableId); } // tester 11-27: another person opens at the top
            OpenId = notableId;
            Card = card;
            edges = sim.RelationshipGraph(true, notableId);
            Build(card);
            if (!sheet.IsOpen)
            {
                UiSound.Play(UiRole.Open); // #96
                cardRoot.style.display = DisplayStyle.Flex;
                sheet.Open();
            }
            if (hud != null) hud.SetOutsideSheet(sheet);
            flownForCard = fly && FlyTo(Who);
            return true;
        }

        /// <summary>#148: open a crowd person's small card. <paramref name="fly"/>: the camera brings their doll above it, as for a notable.</summary>
        public bool OpenCrowd(int index, bool fly = true)
        {
            var card = CrowdCardFor(index);
            if (card == null) return false;
            EnsureUi();
            if (IsOpen) Close();
            CloseBuilding(false);
            var hud = GameHud.Instance;
            if (hud != null) { hud.CloseSheet(); hud.SetCleanMode(false); }
            if (CrowdIndex != index) GameClock.Tel.CardOpened("crowd", index);
            CrowdIndex = index;
            Crowd = card;
            BuildCrowd(card);
            if (!crowdSheet.IsOpen)
            {
                UiSound.Play(UiRole.Open);
                cardRoot.style.display = DisplayStyle.Flex;
                crowdSheet.Open();
            }
            if (hud != null) hud.SetOutsideSheet(crowdSheet);
            flownForCard = fly && FlyTo(Who);
            return true;
        }

        public void CloseCrowd() => CloseCrowd(true);

        void CloseCrowd(bool sound)
        {
            if (!CrowdOpen) return;
            if (sound) UiSound.Play(UiRole.Close);
            CrowdIndex = -1;
            Crowd = null;
            flownForCard = false;
            if (GameHud.Instance != null) GameHud.Instance.SetOutsideSheet(null);
            crowdSheet.Close(() => { if (!AnyOpen && !BuildingOpen) cardRoot.style.display = DisplayStyle.None; });
        }

        /// <summary>The small card of a crowd person, as the planner has them now; null if nobody stands at that index.</summary>
        static CrowdCard CrowdCardFor(int index)
        {
            var sim = Sim;
            var pv = PeopleView.Find();
            var planner = pv != null ? pv.Planner : null;
            if (sim == null || planner == null) return null;
            var r = PersonRef.Crowd(index);
            return sim.CrowdCardOf(r.crowdIndex, planner.JobOf(r), planner.StageOf(r).ToString(), planner.Describe(planner.Plan(r, pv.Now)));
        }

        void BuildCrowd(CrowdCard c)
        {
            crowdName.text = c.name;
            crowdPortrait.Person = c.name;
            crowdJob.text = Cap(c.jobLine);
            crowdDoing.text = GlassType.Lines(c.doing, 15f, 1.35f);
        }

        void RefreshCrowd()
        {
            var card = CrowdCardFor(CrowdIndex);
            if (card == null) { CloseCrowd(); return; }
            Crowd = card;
            BuildCrowd(card);
        }

        public void Close()
        {
            if (!IsOpen) return;
            UiSound.Play(UiRole.Close); // #96
            OpenId = -1;
            Card = null;
            RenameReset(); // #575
            edges.Clear();
            flownForCard = false;
            ResetExpanded(); // #403: every card opens at 30 %
            if (GameHud.Instance != null) GameHud.Instance.SetOutsideSheet(null);
            if (sheet != null) sheet.Close(() => { if (!AnyOpen && !BuildingOpen) cardRoot.style.display = DisplayStyle.None; });
            ClearLines();
            // Camera mode keeps the view it took over (it follows this person, #70): no easing back.
            if (showMeFromCard && ShowMeDirector.Instance != null) ShowMeDirector.Instance.End(GameHud.Instance == null || !GameHud.Instance.CameraMode);
            showMeFromCard = false;
        }

        /// <summary>The card's Pin button: pins this person (or unpins them if they are the pin).</summary>
        public void TogglePin()
        {
            var sim = Sim;
            if (sim == null || !IsOpen) return;
            bool on = sim.TogglePin(OpenId);
            if (on) GameClock.Tel.PinTapped(OpenId);
            UiSound.Play(UiRole.Toggle); // #96
            if (on && GameHud.Instance != null) GameHud.Instance.Toast($"Following {sim.FindNotable(OpenId)?.name}. Their stories come first.", 3f);
            Refresh(true);
            UpdateChip(sim, true);
        }

        bool FlyTo(PersonRef who)
        {
            if (IsOpen && Expanded && who.IsNotable) return FlyAboveTallCard(); // #403
            var cam = Cam;
            var pv = PeopleView.Find();
            if (cam == null || pv == null || !pv.TryGetDollFeet(who, out var feet)) return false;
            float zoom = Mathf.Min(cam.zoom, BoxCameraMath.FlyPersonZoom);
            var focus = ShowMeDirector.AboveCard(cam, feet, zoom, cam.pitch, CardAnchorY);
            cam.ReturnAfterFlight(); // back to the player's view once the card is closed (#146)
            lastFlight = cam.FlyTo(focus, zoom, BoxCameraMath.FlyDefaultSeconds);
            return true;
        }

        // ================================================================== frame
        void Update()
        {
            var sim = Sim;
            if (sim == null) { Close(); CloseCrowd(); CloseBuilding(); SetTag(pinTag, false); return; }
            if (IsOpen && Blocked()) Close();
            if (CrowdOpen && Blocked()) CloseCrowd();
            if (BuildingOpen && (Blocked() || sim.BuildingCardOf(BuildingId) == null)) CloseBuilding();
            if (IsOpen && (Time.unscaledTime >= nextRefresh)) { nextRefresh = Time.unscaledTime + 1f; Refresh(false); ShowDoing(); }
            if (CrowdOpen && Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + 1f; RefreshCrowd(); }
            if ((AnyOpen || BuildingOpen) && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Close(); CloseCrowd(); CloseBuilding(); }
            if (AnyOpen) KeepInView();
            TickGrow(); // #484
            if (Screen.safeArea != lastSafe || Screen.width != lastScreen.x || Screen.height != lastScreen.y) ApplySafeArea();
            UpdateChip(sim, false);
        }

        /// <summary>Rule 5: the card never covers its person. If they walk under it the camera follows, unless the player has moved it since.</summary>
        void KeepInView()
        {
            if (!flownForCard || Time.unscaledTime < nextKeep || overlayRoot?.panel == null) return;
            var cam = Cam;
            var pv = PeopleView.Find();
            if (cam == null || pv == null || cam.IsFlying) return;
            if ((cam.target - lastFlight).sqrMagnitude > ChipStillThere * ChipStillThere) { flownForCard = false; return; }
            if (!pv.TryGetDollTop(Who, out var top)) return;
            var at = ToPanel(Camera.main, top, out bool ok);
            if (ok && at.y < ShownSheet.worldBound.yMin - KeepClear) return;
            nextKeep = Time.unscaledTime + 2f;
            FlyTo(Who);
        }

        /// <summary>The world isn't the player's to touch now: the card closes and world labels hide.</summary>
        static bool Blocked()
        {
            var hud = GameHud.Instance;
            if (hud != null && (hud.CameraMode || hud.SheetOpen || !hud.IsVisible || hud.CleanMode || hud.Hand != GameHud.KitTool.None)) return true;
            var shaping = ShapingView.Instance;
            if (shaping != null && shaping.ShapeMode) return true;
            // (the time-lapse screen's Who opens a card over the past on purpose: #79)
            var bc = BoxCompleteController.Instance;
            if (bc != null && bc.Playing) return true;
            var mp = MomentPlayer.Instance;
            return mp != null && mp.Playing;
        }

        static bool LabelsHidden()
        {
            var hud = GameHud.Instance;
            if (hud != null && (hud.CameraMode || !hud.IsVisible || hud.SheetOpen)) return true;
            var tl = TimeLapseView.Find();
            if (tl != null && tl.Active) return true;
            var bc = BoxCompleteController.Instance;
            return bc != null && bc.Playing;
        }

        void UpdateChip(SimCore sim, bool force)
        {
            var hud = GameHud.Instance;
            if (hud == null) return;
            var p = sim.Pinned;
            string text = p == null ? null : p.alive ? p.name + PinSoftSign(sim, p) : p.name + " (remembered)"; // #790: " · slowing" in their last days
            int id = p?.id ?? -1;
            if (!force && text == chipText && id == chipId) return;
            chipText = text; chipId = id;
            hud.SetPinChip(text, id < 0 ? null : () => ChipTapped(id));
        }

        // D2: a tap flies to the pinned person, a second tap opens the card. "Second" means the camera is still where the first
        // took it (or on its way): move it off them and a tap flies again. Someone with no doll to fly to gets the card at once.
        void ChipTapped(int id)
        {
            var cam = Cam;
            bool there = id == chipFlownId && cam != null && (cam.IsFlying || (cam.target - chipFlownTo).sqrMagnitude < ChipStillThere * ChipStillThere);
            if (!there && FlyTo(PersonRef.Notable(id))) { chipFlownId = id; chipFlownTo = lastFlight; return; }
            chipFlownId = -1;
            Open(id, there);
        }

        /// <summary>#320: the pinned name's opacity now (0 when hidden or zoomed out), for tests.</summary>
        public float PinTagOpacity { get; private set; }

        void LateUpdate()
        {
            RideKeyboard(); // #575
            var sim = Sim;
            var pv = PeopleView.Find();
            var cam = Camera.main;
            if (overlayRoot == null) EnsureUi();
            bool hide = sim == null || pv == null || cam == null || overlayRoot.panel == null || LabelsHidden();
            if (hide) plates.Clear(); else PlatesOn(overlayRoot.panel, plates); // #801
            // the pin's gold tag over their head
            var pinned = hide ? null : sim.Pinned;
            bool pinOn = pinned != null && pinned.alive && Place(pinTag, pv, cam, PersonRef.Notable(pinned.id));
            if (pinOn) pinTag.Word = (IsOpen && OpenId == pinned.id ? TagWord(pinned.name) : pinned.name) + PinSoftSign(sim, pinned); // #653; #790: a soft sign when they are in their last days
            // #320: zoomed out, the pinned name fades away (the pin, the follow and the chip stay)
            var rig = pinOn ? cam.GetComponent<BoxCamera>() : null;
            float pinFade = rig != null ? BoxCameraMath.PinTagOpacity(rig.zoom) : 1f;
            PinTagOpacity = pinOn ? pinFade : 0f;
            if (pinOn) pinTag.style.opacity = pinFade;
            bool pinDrawn = pinOn && pinFade > 0.01f;
            SetTag(pinTag, pinDrawn);
            PinTagShown = pinOn;
            if (!pinOn) { PinLift = 0f; PinLiftTarget = 0f; pinLiftVel = 0f; }
            // the open card's person (when not the pin): a paper tag
            bool named = CrowdOpen || (IsOpen && Card != null && Card.alive && (pinned == null || pinned.id != OpenId));
            bool nameOn = !hide && named && Place(nameTag, pv, cam, Who);
            if (nameOn) nameTag.Word = CrowdOpen ? Crowd.name : TagWord(Card.name); // #653: and what they're doing
            SetTag(nameTag, nameOn);
            // relationship lines
            drawn.Clear(); drawnTo.Clear(); leaders.Clear();
            int used = 0;
            placed.Clear();
            if (pinDrawn) Claim(pinTag);
            if (nameOn) Claim(nameTag);
            ClaimDoll(pv, cam);
            foreach (var r in plates) placed.Add(new Vector4(r.center.x, r.center.y, r.width, r.height)); // #801: tie labels go round a caption or a toast
            if (!hide && IsOpen && Card != null && Card.alive && pv.TryGetDollTop(PersonRef.Notable(OpenId), out var meW))
            {
                var me = ToPanel(cam, meW, out bool meOk);
                if (meOk) used = LayTies(sim, pv, cam, me);
            }
            for (int i = used; i < tieLabels.Count; i++) tieLabels[i].style.display = DisplayStyle.None;
            linesLayer?.MarkDirtyRepaint();
        }

        readonly List<RelMarker> ties = new();
        readonly Dictionary<int, string> tieWords = new();
        readonly Dictionary<int, TieKind> tieKinds = new();
        readonly List<LeaderRoute> leaders = new();
        readonly List<(int label, Vector2 at, Vector2 size, Vector2 anchor)> leadersWanted = new();
        readonly List<LabelBox> otherLabels = new();
        /// <summary>#194: labels drawn at most; the rest are "+N" and every tie is in the card. Labels shown last frame and leader lines (tests).</summary>
        public const int MaxLabels = 4;
        public int LeadersDrawn => leaders.Count;
        /// <summary>#209: the leader lines drawn last frame, in overlay points (tests).</summary>
        public IReadOnlyList<LeaderRoute> Leaders => leaders;
        /// <summary>Tests: when set, each frame's routing inputs are added here.</summary>
        public static List<string> DebugRoutes;
        public int OverflowShown { get; private set; }
        const float TieTop = 120f, TieH = 66f, TieMaxW = 470f;

        static RelKind RelOf(TieKind k) => k switch
        {
            TieKind.Partner => RelKind.Partner, TieKind.Parent => RelKind.Parent, TieKind.Child => RelKind.Child, TieKind.Sibling => RelKind.Sibling,
            TieKind.Friend or TieKind.MadeUp => RelKind.Friend, TieKind.Rival => RelKind.Rival, TieKind.Mentor or TieKind.Apprentice => RelKind.Mentor, _ => RelKind.Other,
        };

        static string GroupWord(RelKind k) => k switch { RelKind.Child => "kids", RelKind.Sibling => "siblings", _ => "friends" };

        /// <summary>#194: the arcs, then the labels through <see cref="MarkerLayout"/>: people close together share one ("kids ×3"), at most <see cref="MaxLabels"/>
        /// show, none lands on another, and one pushed away from its person gets a thin line back. Returns the labels used.</summary>
        int LayTies(SimCore sim, PeopleView pv, Camera cam, Vector2 me)
        {
            ties.Clear(); tieWords.Clear(); tieKinds.Clear();
            float widest = 200f;
            foreach (var e in edges.OrderBy(x => Rank(x.kind)).ThenBy(x => x.a + x.b))
            {
                int other = e.a == OpenId ? e.b : e.a;
                if (!pv.TryGetDollTop(PersonRef.Notable(other), out var oW)) continue;
                var o = ToPanel(cam, oW, out bool ok);
                if (!ok || (o - me).magnitude < 20f) continue;
                if (drawn.Count < MaxLines)
                {
                    var mid = (me + o) * 0.5f;
                    var ctrl = mid + Vector2.down * Mathf.Min(160f, (o - me).magnitude * 0.3f); // an arc, up over the heads
                    drawn.Add((me, ctrl, o, e.kind));
                    drawnTo.Add(other);
                }
                var all = Card.family.Concat(Card.friends).Concat(Card.rivals).Concat(Card.mentors).Where(t => t.otherId == other).ToList();
                var tie = all.FirstOrDefault(t => t.kind == e.kind || (e.kind == TieKind.Parent && t.kind == TieKind.Child) || (e.kind == TieKind.Mentor && t.kind == TieKind.Apprentice)) ?? all.FirstOrDefault(); // the label says what the line's colour says
                string first = sim.FindNotable(other)?.name ?? "";
                string word = tie != null ? $"{first} · {tie.label}" : $"{first} · {e.label}";
                tieWords[other] = word;
                tieKinds[other] = tie?.kind ?? e.kind;
                widest = Mathf.Max(widest, word.Length * 19f + 100f);
                ties.Add(new RelMarker(other, RelOf(tieKinds[other]), o.x, o.y - TieTop));
            }
            float W = overlayRoot.layout.width, w = Mathf.Min(widest, TieMaxW);
            float bottom = (IsOpen && sheet.worldBound.height > 0f ? sheet.worldBound.yMin : overlayRoot.layout.height) - 16f;
            var res = MarkerLayout.Layout(ties, w, TieH, W, Mathf.Max(TieH, bottom - TieTop), MaxLabels);
            int used = 0;
            foreach (var p in res.placed)
            {
                var label = TieLabel(used++);
                bool group = p.Count > 1;
                label.Word = group ? $"{GroupWord(p.kind)} ×{p.Count}" : tieWords[p.ids[0]];
                label.Mark = MarkOf(tieKinds[p.ids[0]]);
                var size = new Vector2(Sized(label.resolvedStyle.width, label.Word.Length * 19f + 100f), Sized(label.resolvedStyle.height, TieH));
                var spot = new Vector2(p.x, p.y + TieTop);
                var at = Hit(spot, size) >= 0 ? FarEnd(spot, size) : spot; // the name tag and the doll are claimed too
                if (UnderPlate(new Rect(at - size * 0.5f, size))) { label.style.display = DisplayStyle.None; TagsUnderPlate++; continue; } // #801: no room clear of it
                placed.Add(new Vector4(at.x, at.y, size.x, size.y));
                label.style.left = at.x;
                label.style.top = at.y;
                label.style.display = DisplayStyle.Flex;
                var anchor = new Vector2(p.anchorX, p.anchorY + TieTop);
                if (p.leader || (at - spot).magnitude > TieH * 1.2f || MarkerLayout.GapTo(new LabelBox(at.x, at.y, size.x, size.y), anchor.x, anchor.y) > MarkerLayout.LeaderGap) leadersWanted.Add((placed.Count - 1, at, size, anchor));
            }
            OverflowShown = res.overflow;
            if (res.overflow > 0)
            {
                var more = TieLabel(used++);
                more.Word = "+" + res.overflow;
                more.Mark = "person";
                var size = new Vector2(Sized(more.resolvedStyle.width, more.Word.Length * 19f + 100f), Sized(more.resolvedStyle.height, TieH));
                var at = FarEnd(me + new Vector2(0f, -TieH), size);
                bool under = UnderPlate(new Rect(at - size * 0.5f, size)); // #801
                if (under) TagsUnderPlate++;
                else placed.Add(new Vector4(at.x, at.y, size.x, size.y));
                more.style.left = at.x;
                more.style.top = at.y;
                more.style.display = under ? DisplayStyle.None : DisplayStyle.Flex;
            }
            // Tester run 8: once every label has its place, each leader goes round the others.
            LabelBox Drawn(int k) => new LabelBox(placed[k].x, placed[k].y, placed[k].z, placed[k].w);
            foreach (var (label, at, size, anchor) in leadersWanted)
            {
                otherLabels.Clear();
                for (int k = 0; k < placed.Count; k++)
                    if (k != label) otherLabels.Add(Drawn(k));
                leaders.Add(MarkerLayout.RouteLeader(Drawn(label), anchor.x, anchor.y, otherLabels));
                if (DebugRoutes != null) DebugRoutes.Add($"me {Drawn(label).x:0},{Drawn(label).y:0} {size.x:0}x{size.y:0} to {anchor} others " + string.Join(" ", otherLabels.Select(o => $"[{o.x:0},{o.y:0} {o.w:0}x{o.h:0}]")));
            }
            leadersWanted.Clear();
            return used;
        }

        static int Rank(TieKind k) => k switch
        {
            TieKind.Partner => 0, TieKind.Rival => 1, TieKind.Parent or TieKind.Child => 2, TieKind.Friend => 3,
            TieKind.Sibling => 4, TieKind.Mentor or TieKind.Apprentice => 5, TieKind.MadeUp => 6, _ => 7,
        };

        /// <summary>The mark on a tie's label: the line says it too, so colour never carries it alone (board 3.2).</summary>
        public static string MarkOf(TieKind k) => k switch
        {
            TieKind.Rival => "alert",
            TieKind.Friend or TieKind.MadeUp => "star",
            TieKind.Mentor or TieKind.Apprentice => "book",
            TieKind.Shared => "scroll",
            _ => "person",
        };

        static float Sized(float measured, float estimate) => float.IsNaN(measured) || measured < 1f ? estimate : measured;

        /// <summary>Holds a tag's room so no tie label lands on it. A tag hangs from its point: its bottom edge is at <c>top</c>.</summary>
        void Claim(GlassTag tag)
        {
            float w = Sized(tag.resolvedStyle.width, tag.Word.Length * 22f + 80f), h = Sized(tag.resolvedStyle.height, 72f);
            placed.Add(new Vector4(tag.style.left.value.value, tag.style.top.value.value - h * 0.5f, w, h));
        }

        /// <summary>No tie label on the person the card is about.</summary>
        void ClaimDoll(PeopleView pv, Camera cam)
        {
            if (!IsOpen || pv == null || cam == null || overlayRoot.panel == null) return;
            if (!pv.TryGetDollTop(PersonRef.Notable(OpenId), out var top) || !pv.TryGetDollFeet(PersonRef.Notable(OpenId), out var feet)) return;
            var a = ToPanel(cam, top, out bool okA);
            var b = ToPanel(cam, feet, out bool okB);
            if (okA && okB) placed.Add(new Vector4((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 80f, Mathf.Abs(b.y - a.y) + 8f));
        }

        int Hit(Vector2 at, Vector2 size)
        {
            for (int k = 0; k < placed.Count; k++)
                if (Mathf.Abs(placed[k].x - at.x) < (placed[k].z + size.x) * 0.5f + 4f && Mathf.Abs(placed[k].y - at.y) < (placed[k].w + size.y) * 0.5f + 4f) return k;
            return -1;
        }

        /// <summary>A label's centre: touching the far end of its line (over it first, then around it), on screen, above the card, and clear of
        /// the name tag and of every earlier label. Only in a crowd does it leave the end, downward, then upward once the card is in the way.</summary>
        Vector2 FarEnd(Vector2 end, Vector2 size)
        {
            const float Edge = 16f, Off = 14f, TopMin = 120f;
            float halfW = size.x * 0.5f, halfH = size.y * 0.5f, W = overlayRoot.layout.width;
            float bottom = (IsOpen && sheet.worldBound.height > 0f ? sheet.worldBound.yMin : overlayRoot.layout.height) - halfH - Edge;
            float top = TopMin + halfH;
            Vector2 Keep(Vector2 p) => new(Mathf.Clamp(p.x, halfW + Edge, Mathf.Max(halfW + Edge, W - halfW - Edge)), Mathf.Clamp(p.y, top, Mathf.Max(top, bottom)));
            float dy = halfH + Off, dx = halfW + Off;
            var at = Keep(end + new Vector2(0f, -dy));
            if (Hit(at, size) < 0) return at;
            foreach (var near in new[] { new Vector2(dx, -dy), new Vector2(-dx, -dy), new Vector2(0f, dy), new Vector2(dx, dy), new Vector2(-dx, dy), new Vector2(dx, 0f), new Vector2(-dx, 0f) })
            {
                var p = Keep(end + near);
                if (Hit(p, size) < 0) return p;
            }
            float dir = 1f;
            for (int tries = 0; tries < 2 * MaxLines + 4; tries++)
            {
                int hit = Hit(at, size);
                if (hit < 0) break;
                float step = (placed[hit].w + size.y) * 0.5f + 8f;
                float next = placed[hit].y + dir * step;
                if (dir > 0f && next > bottom) { dir = -1f; next = placed[hit].y - step; }
                if (next < top) break;
                at.y = next;
            }
            return at;
        }

        Vector2 ToPanel(Camera cam, Vector3 world, out bool ok)
        {
            var s = cam.WorldToScreenPoint(world);
            ok = s.z > 0f && s.x >= 0f && s.x <= Screen.width && s.y >= 0f && s.y <= Screen.height;
            return RuntimePanelUtils.ScreenToPanel(overlayRoot.panel, new Vector2(s.x, Screen.height - s.y));
        }

        bool Place(VisualElement tag, PeopleView pv, Camera cam, PersonRef who)
        {
            if (!pv.TryGetDollTop(who, out var w)) return false;
            var p = ToPanel(cam, w, out bool ok);
            if (!ok) return false;
            // keep clear of the card: a person under it has no tag
            if (AnyOpen && ShownSheet != null && ShownSheet.worldBound.height > 0f && p.y > ShownSheet.worldBound.yMin) return false;
            // the tag hangs from its point (Game.uss translates it): keep its half width on screen
            float half = tag.resolvedStyle.width * 0.5f;
            float W = overlayRoot.layout.width;
            if (float.IsNaN(half)) half = 0f;
            tag.style.left = W > 0f ? Mathf.Clamp(p.x, half + 16f, Mathf.Max(half + 16f, W - half - 16f)) : p.x;
            float top = p.y - 10f;
            if (tag == pinTag)
            {
                var s = cam.WorldToScreenPoint(w); PinTagScreen = new Vector2(s.x, s.y);
                top -= LiftPin(pv, cam, who, tag.style.left.value.value, top, Sized(tag.resolvedStyle.width, 160f), Sized(tag.resolvedStyle.height, 72f));
            }
            tag.style.top = top;
            // #801: a caption plate or a toast over the tag's spot hides it ("Hob · cheering" under "All tidy…"); it comes back when they go
            float tw = Sized(tag.resolvedStyle.width, 120f), th = Sized(tag.resolvedStyle.height, 40f);
            if (UnderPlate(new Rect(tag.style.left.value.value - tw * 0.5f, top - th, tw, th)))
            {
                TagsUnderPlate++;
                return false;
            }
            return true;
        }

        /// <summary>#801: tags and tie labels hidden because a caption plate or a toast was over them, counted per frame drawn (tests).</summary>
        public int TagsUnderPlate { get; private set; }

        /// <summary>#801: the caption plates and toasts on screen this frame (panel px).</summary>
        readonly List<Rect> plates = new();

        bool UnderPlate(Rect r)
        {
            foreach (var p in plates) if (p.Overlaps(r)) return true;
            return false;
        }

        /// <summary>#801: every caption plate (<c>kg-caption</c>) and toast (<c>kg-toast</c>) shown on <paramref name="panel"/>, in panel px. The HUD's
        /// toast and the scenes' captions share the overlay's panel (one <see cref="GameUiPanel.Settings"/>).</summary>
        public static void PlatesOn(IPanel panel, List<Rect> into)
        {
            into.Clear();
            var tree = panel?.visualTree;
            if (tree == null) return;
            void Check(VisualElement c)
            {
                if (c.ClassListContains(GlassMotion.CaptionOff) || c.ClassListContains(GlassMotion.FadeOff)) return;
                var b = c.worldBound;
                if (float.IsNaN(b.height) || b.height <= 1f || b.width <= 1f) return;
                for (var p = c; p != null; p = p.parent)
                    if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity < 0.05f) return;
                into.Add(b);
            }
            tree.Query(className: "kg-caption").ForEach(Check);
            tree.Query(className: "kg-toast").ForEach(Check);
        }

        /// <summary>
        /// #606: how far up the pin tag goes this frame. Every speech mark, chatter mark and bubble on screen is a blocker; a tag whose box meets
        /// one goes up to rest above it (or, with no room at the top of the screen, down below the feet), and eases back once nothing is there.
        /// Worked out from the tag's resting spot each frame, so it doesn't chase its own lifted box.
        /// </summary>
        float LiftPin(PeopleView pv, Camera cam, PersonRef who, float cx, float baseTop, float w, float h)
        {
            blockers.Clear();
            marksTmp.Clear();
            float k = Screen.width > 0 ? overlayRoot.layout.width / Screen.width : 1f;
            foreach (var c in ChatterView.Drawing) c.ScreenMarks(marksTmp);
            foreach (var m in marksTmp)
            {
                var a = RuntimePanelUtils.ScreenToPanel(overlayRoot.panel, m.rect.position);
                blockers.Add(new Rect(a.x, a.y, m.rect.width * k, m.rect.height * k));
            }
            foreach (var b in GlassBubble.OnPanel)
                if (b.Showing && b.panel == overlayRoot.panel) blockers.Add(b.worldBound);
            float lift = 0f, x0 = cx - w * 0.5f, x1 = cx + w * 0.5f;
            for (int pass = 0; pass < 6; pass++)
            {
                float bottom = baseTop - lift, topEdge = bottom - h;
                int hit = -1;
                for (int i = 0; i < blockers.Count; i++)
                {
                    var r = blockers[i];
                    if (r.xMax > x0 && r.xMin < x1 && r.yMax > topEdge && r.yMin < bottom && (hit < 0 || r.yMin < blockers[hit].yMin)) hit = i;
                }
                if (hit < 0) break;
                lift = baseTop - (blockers[hit].yMin - PinGap);
            }
            // no room above (the HUD's strip): below the feet instead
            if (lift > 0f && baseTop - lift - h < FarEndTopMin && pv.TryGetDollFeet(who, out var feetW))
            {
                var f = ToPanel(cam, feetW, out bool ok);
                if (ok) lift = baseTop - (f.y + h + PinGap);
            }
            PinLiftTarget = lift;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            PinLift = Mathf.Abs(lift - PinLift) < 0.5f ? lift : Mathf.SmoothDamp(PinLift, lift, ref pinLiftVel, PinLiftSeconds, float.MaxValue, dt);
            return PinLift;
        }

        /// <summary>The highest a lifted pin tag may reach (panel px from the top): the HUD's strip, as the tie labels keep.</summary>
        const float FarEndTopMin = 120f;

        /// <summary>Debug (#606): a speech mark over the pinned person for 8 s, to see the name pin lift clear of it.</summary>
        public static string DebugSpeechOverPin()
        {
            var sim = Sim;
            if (sim == null || sim.Pinned == null) return "pin someone first";
            return ShowMeDirector.DebugSpeechOver(PersonRef.Notable(sim.Pinned.id), 8f);
        }

        static void SetTag(VisualElement tag, bool on) { if (tag != null) tag.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        void ClearLines()
        {
            drawn.Clear(); drawnTo.Clear(); leaders.Clear(); OverflowShown = 0;
            foreach (var l in tieLabels) l.style.display = DisplayStyle.None;
            linesLayer?.MarkDirtyRepaint();
        }

        GlassTag TieLabel(int i)
        {
            while (tieLabels.Count <= i)
            {
                var l = new GlassTag("", TagKind.Tie, "person") { name = "pc-tie-" + tieLabels.Count, InWorld = true };
                l.style.display = DisplayStyle.None;
                overlayRoot.Add(l);
                tieLabels.Add(l);
            }
            return tieLabels[i];
        }

        // Board 3.2: paper, with the line telling the tie. Family is a paper line with a moss heart, friends and teachers a plain paper
        // line, rivals dotted, those who only share stories a thin one. A soft under-stroke, so a line reads on grass and on paths alike.
        const float LeaderWidth = 3.5f, PlainWidth = 8.25f, FamilyWidth = 13.75f, HeartWidth = 5.5f, SharedWidth = 5.5f, DotLength = 8.25f, DotGap = 16.5f;

        void DrawLines(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            p.lineCap = LineCap.Round;
            foreach (var d in drawn)
            {
                bool family = d.kind is TieKind.Partner or TieKind.Parent or TieKind.Child or TieKind.Sibling;
                float w = family ? FamilyWidth : d.kind == TieKind.Shared ? SharedWidth : PlainWidth;
                if (d.kind == TieKind.Rival)
                {
                    Dotted(p, d.a, d.c, d.b, underCol, w + 5f);
                    Dotted(p, d.a, d.c, d.b, lineCol, w);
                }
                else
                {
                    Solid(p, d.a, d.c, d.b, underCol, w + 5f);
                    Solid(p, d.a, d.c, d.b, lineCol, w);
                    if (family) Solid(p, d.a, d.c, d.b, innerCol, HeartWidth);
                }
                // a dot at the far end, on the other person
                p.fillColor = lineCol;
                p.BeginPath(); p.Arc(d.b, w + 3f, 0f, 360f); p.Fill();
            }
            foreach (var l in leaders) // #194: a label pushed off its person
            {
                void Line()
                {
                    p.BeginPath(); p.MoveTo(new Vector2(l.ax, l.ay));
                    if (l.bends) p.LineTo(new Vector2(l.vx, l.vy));
                    if (l.twice) p.LineTo(new Vector2(l.wx, l.wy));
                    if (l.thrice) p.LineTo(new Vector2(l.ux, l.uy));
                    p.LineTo(new Vector2(l.bx, l.by)); p.Stroke();
                }
                p.strokeColor = underCol; p.lineWidth = LeaderWidth + 3f;
                Line();
                p.strokeColor = lineCol; p.lineWidth = LeaderWidth;
                Line();
            }
        }

        static void Solid(Painter2D p, Vector2 a, Vector2 c, Vector2 b, Color col, float w)
        {
            p.strokeColor = col;
            p.lineWidth = w;
            p.BeginPath(); p.MoveTo(a); p.QuadraticCurveTo(c, b); p.Stroke();
        }

        /// <summary>A painter has no dash, so the dots are walked along the curve.</summary>
        static void Dotted(Painter2D p, Vector2 a, Vector2 c, Vector2 b, Color col, float w)
        {
            const int Steps = 64;
            p.strokeColor = col;
            p.lineWidth = w;
            var prev = a;
            float along = 0f, period = DotLength + DotGap;
            p.BeginPath();
            for (int i = 1; i <= Steps; i++)
            {
                float t = i / (float)Steps, u = 1f - t;
                var at = u * u * a + 2f * u * t * c + t * t * b;
                if (along % period < DotLength) { p.MoveTo(prev); p.LineTo(at); }
                along += (at - prev).magnitude;
                prev = at;
            }
            p.Stroke();
        }

        // ================================================================== building the UI
        void EnsureUi()
        {
            if (overlayGo != null && cardGo != null) return;
            overlayGo = new GameObject("PersonOverlay") { hideFlags = HideFlags.DontSave };
            overlayGo.transform.SetParent(transform, false);
            var od = overlayGo.AddComponent<UIDocument>();
            od.panelSettings = GameUiPanel.Settings;
            od.sortingOrder = 9; // under the HUD
            overlayRoot = new VisualElement { name = "pc-overlay", pickingMode = PickingMode.Ignore };
            overlayRoot.AddToClassList("hud-fill");
            od.rootVisualElement.Add(overlayRoot);
            linesLayer = new VisualElement { name = "pc-lines", pickingMode = PickingMode.Ignore };
            linesLayer.AddToClassList("hud-fill");
            linesLayer.AddToClassList("pc-lines");
            linesLayer.generateVisualContent += DrawLines;
            linesLayer.RegisterCallback<CustomStyleResolvedEvent>(e =>
            {
                if (e.customStyle.TryGetValue(LineProp, out var line)) lineCol = line;
                if (e.customStyle.TryGetValue(InnerProp, out var inner)) innerCol = inner;
                if (e.customStyle.TryGetValue(UnderProp, out var under)) underCol = under;
                linesLayer.MarkDirtyRepaint();
            });
            overlayRoot.Add(linesLayer);
            pinTag = Tag("pc-pin-tag", TagKind.Pin);
            nameTag = Tag("pc-name-tag", TagKind.Name);

            cardGo = new GameObject("PersonCard") { hideFlags = HideFlags.DontSave };
            cardGo.transform.SetParent(transform, false);
            var cd = cardGo.AddComponent<UIDocument>();
            cd.panelSettings = GameUiPanel.Settings;
            cd.sortingOrder = 12; // over the HUD's bottom row
            cardRoot = new VisualElement { name = "person-card-root", pickingMode = PickingMode.Ignore };
            cardRoot.AddToClassList("hud-fill");
            cardRoot.style.display = DisplayStyle.None;
            cd.rootVisualElement.Add(cardRoot);
            sheet = new GlassSheet { name = "person-card" };
            sheet.style.display = DisplayStyle.None;
            cardRoot.Add(sheet);

            var head = new VisualElement();
            head.AddToClassList("pc-head");
            portrait = new GlassPortrait("") { name = "person-card-portrait" };
            head.Add(portrait);
            title = new Label { name = "person-card-name", pickingMode = PickingMode.Ignore };
            title.AddToClassList("type-sheet");
            title.AddToClassList("pc-name");
            head.Add(title);
            pinButton = new GlassButton("Pin", TogglePin, ButtonKind.Secondary, UiRole.None) { name = "person-card-pin", Compact = true };
            head.Add(pinButton);
            head.Add(new GlassButton("", Close, ButtonKind.Icon, UiRole.None) { name = "person-card-close", Icon = "close" });
            sheet.Add(head);
            BuildExpandUi(head); // #403
            subtitle = new Label { name = "person-card-sub", pickingMode = PickingMode.Ignore };
            subtitle.AddToClassList("type-sub");
            subtitle.AddToClassList("pc-sub");
            sheet.Add(subtitle);

            tabs = new GlassTabs("Family", "Friends", "Story") { name = "person-card-tabs" }; // #774 card B
            tabs.AddToClassList("pc-tabs");
            tabs.Tab(0).name = "person-card-tab-family";
            tabs.Tab(1).name = "person-card-tab-friends";
            tabs.Tab(2).name = "person-card-tab-story";
            for (int i = 0; i < 3; i++)
            {
                // a button with children no longer lays out its own text: the word is a child, the count beside it
                var word = new Label(tabs.Tab(i).text) { pickingMode = PickingMode.Ignore };
                word.AddToClassList("pc-tab-word");
                tabs.Tab(i).text = "";
                tabs.Tab(i).Add(word);
                if (i == 2) break;
                var count = new Label { name = "person-card-tab-count-" + i, pickingMode = PickingMode.Ignore };
                count.AddToClassList("pc-tab-count");
                tabs.Tab(i).Add(count);
                tabCounts[i] = count;
            }
            tabs.Changed += i => { Tab = (CardTab)i; if (Card != null) Build(Card); body.scrollOffset = Vector2.zero; };
            sheet.Add(tabs);

            var scroll = new GlassScroll { WholeRows = true };
            bodyScroll = scroll;
            scroll.AddToClassList("pc-scroll");
            body = scroll.View;
            body.name = "person-card-body";
            body.contentContainer.AddToClassList("pc-scroll-pad");
            sheet.Add(scroll);
            BuildCrowdUi();
            BuildBuildingUi();
            ApplySafeArea();
        }

        /// <summary>Board S34Acting: portrait, first name and Close in one row, the job under them, then what they're doing. As tall as
        /// that takes, so the person stands clear of it.</summary>
        void BuildCrowdUi()
        {
            crowdSheet = new GlassSheet(SheetHeight.Content) { name = "crowd-card" };
            crowdSheet.AddToClassList("pc-crowd");
            crowdSheet.style.display = DisplayStyle.None;
            cardRoot.Add(crowdSheet);
            var head = new VisualElement();
            head.AddToClassList("pc-head");
            crowdPortrait = new GlassPortrait("") { name = "crowd-card-portrait" };
            head.Add(crowdPortrait);
            crowdName = new Label { name = "crowd-card-name", pickingMode = PickingMode.Ignore };
            crowdName.AddToClassList("type-sheet");
            crowdName.AddToClassList("pc-name");
            head.Add(crowdName);
            head.Add(new GlassButton("", CloseCrowd, ButtonKind.Icon, UiRole.None) { name = "crowd-card-close", Icon = "close" });
            crowdSheet.Add(head);
            crowdJob = new Label { name = "crowd-card-job", pickingMode = PickingMode.Ignore };
            crowdJob.AddToClassList("type-sub");
            crowdJob.AddToClassList("pc-sub");
            crowdSheet.Add(crowdJob);
            crowdDoing = new Label { name = "crowd-card-doing", pickingMode = PickingMode.Ignore, enableRichText = true };
            crowdDoing.AddToClassList("type-body");
            crowdDoing.AddToClassList("pc-line");
            crowdSheet.Add(crowdDoing);
        }

        GlassTag Tag(string name, TagKind kind)
        {
            var t = new GlassTag("", kind) { name = name, InWorld = true };
            t.style.display = DisplayStyle.None;
            overlayRoot.Add(t);
            return t;
        }

        void ApplySafeArea()
        {
            lastSafe = Screen.safeArea;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (sheet == null) return;
            var i = GameUiPanel.SafeInsets(lastSafe, Screen.width, Screen.height);
            bool tight = GlassSheet.IsShort(Screen.width, Screen.height);
            sheet.SetInsets(i, tight ? GlassSheet.ShortBottomPad : GlassSheet.BottomPad);
            sheet.EnableInClassList("pc--short", tight);
            crowdSheet.SetInsets(i, tight ? GlassSheet.ShortBottomPad : GlassSheet.BottomPad);
            buildingSheet.SetInsets(i, tight ? GlassSheet.ShortBottomPad : GlassSheet.BottomPad);
        }

        void Refresh(bool force)
        {
            var sim = Sim;
            if (sim == null || !IsOpen) return;
            var card = sim.PersonCardOf(OpenId);
            if (card == null) { Close(); return; }
            string s = Signature(card);
            Card = card;
            if (!force && s == sig) return;
            if (!force && RenameOpen && renameField != null) return; // #575: a redraw would drop what is being typed
            edges = sim.RelationshipGraph(true, OpenId);
            float scroll = body != null ? body.scrollOffset.y : 0f;
            Build(card);
            if (body != null) body.scrollOffset = new Vector2(0f, scroll);
        }

        static string Signature(PersonCard c)
        {
            var sb = new StringBuilder();
            sb.Append(c.id).Append('|').Append(c.fullName).Append('|').Append(c.age).Append('|').Append(c.alive).Append('|').Append(c.roleLine).Append('|').Append(c.keeperLine).Append('|').Append(c.frailLine).Append('|').Append(c.pinned)
              .Append('|').Append(c.relics.Count).Append('|').Append(c.quote?.text);
            foreach (var t in c.family.Concat(c.friends).Concat(c.rivals).Concat(c.mentors)) sb.Append('|').Append(t.otherId).Append(t.otherName).Append(t.kind).Append(t.otherAlive);
            foreach (var st in c.timeline) sb.Append('|').Append(st.entryId);
            foreach (var t in c.family.Concat(c.friends).Concat(c.rivals).Concat(c.mentors)) sb.Append('|').Append(t.story?.entryId ?? -1);
            return sb.ToString();
        }

        /// <summary>#653 (playtest: you couldn't see what a notable was doing): while their card is open, their tag over the doll reads
        /// "Name · doing" ("Mira · gathering"), the planner's verb without the place. The card itself has no room for another row (its board).
        /// Empty for the dead or when nobody plans them.</summary>
        public string DoingNow { get; private set; } = "";

        void ShowDoing()
        {
            string doing = "";
            var pv = PeopleView.Find();
            var planner = pv != null ? pv.Planner : null;
            if (IsOpen && Card != null && Card.alive && planner != null)
            {
                string report = planner.Describe(planner.Plan(PersonRef.Notable(OpenId), pv.Now));
                int verb = string.IsNullOrEmpty(report) ? -1 : report.IndexOf(" is ", System.StringComparison.Ordinal);
                if (verb >= 0) doing = ShortDoing(report.Substring(verb + 4));
            }
            DoingNow = doing;
        }

        /// <summary>"gathering at the dry hollow." → "gathering": the verb phrase before its place, at most three words.</summary>
        public static string ShortDoing(string phrase)
        {
            if (string.IsNullOrEmpty(phrase)) return "";
            phrase = phrase.TrimEnd('.', ' ');
            foreach (var cut in new[] { " at ", " by ", " in ", " on ", " near ", " with ", " to ", " for ", ", " })
            {
                int i = phrase.IndexOf(cut, System.StringComparison.Ordinal);
                if (i > 0) phrase = phrase.Substring(0, i);
            }
            var words = phrase.Split(' ');
            return words.Length <= 3 ? phrase : string.Join(" ", words, 0, 3);
        }

        /// <summary>#790: the pinned elder in their last days: " · slowing" after the name (soft, no number). Nothing otherwise.</summary>
        public static string PinSoftSign(SimCore sim, Notable pinned) => sim.FrailTagWord(pinned) is { Length: > 0 } w ? " · " + w : "";

        string TagWord(string name) => string.IsNullOrEmpty(DoingNow) ? name : name + " · " + DoingNow;

        void Build(PersonCard c)
        {
            sig = Signature(c);
            title.text = c.fullName;
            portrait.Person = c.name;
            var sub = new List<string>();
            if (!string.IsNullOrEmpty(c.roleLine)) sub.Add(Cap(c.roleLine));
            sub.Add(c.alive ? $"{c.age} years" : $"{c.bornYear}–{c.diedYear}");
            if (!string.IsNullOrEmpty(c.trait)) sub.Add(c.trait);
            subtitle.text = string.Join(" · ", sub);
            ShowDoing();
            pinButton.text = c.pinned ? "Pinned" : "Pin";
            pinButton.Marked("pin", c.pinned);
            pinButton.style.display = c.alive || c.pinned ? DisplayStyle.Flex : DisplayStyle.None;
            tabs.Select((int)Tab, false);
            var kin = FamilyShown(c);
            var friends = FriendsShown(c, out int more);
            tabCounts[0].text = kin.Count.ToString();
            tabCounts[1].text = friends.Count.ToString();
            tabCounts[0].style.display = kin.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            tabCounts[1].style.display = friends.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            body.Clear();
            if (Tab == CardTab.Family) BuildFamily(c, kin);
            else if (Tab == CardTab.Friends) BuildFriends(friends, more);
            else BuildStory(c);
        }

        // ================================================================== #774 card B: Family, Friends, Story
        /// <summary>The family, one face each (a partner who is also a cousin shows once), in the Family tab's order.</summary>
        static List<PersonTie> FamilyShown(PersonCard c)
        {
            var seen = new HashSet<int>();
            return c.family.Where(t => t.kind == TieKind.Partner).Concat(c.family.Where(t => t.kind == TieKind.Parent))
                .Concat(c.family.Where(t => t.kind == TieKind.Child)).Concat(c.family.Where(t => t.kind == TieKind.Sibling))
                .Where(t => seen.Add(t.otherId)).ToList();
        }

        /// <summary>Shared-stories people listed by name on the Friends tab; the rest are counted in a line under them.</summary>
        public const int SharedShown = 2;

        /// <summary>The Friends tab's rows: friends (and those made up after a feud), rivals, mentors and apprentices, then the two people
        /// most often in their stories. <paramref name="more"/>: the others often in their stories.</summary>
        static List<PersonTie> FriendsShown(PersonCard c, out int more)
        {
            var seen = new HashSet<int>();
            var list = c.friends.Where(t => t.kind != TieKind.Shared).Concat(c.rivals).Concat(c.mentors).Where(t => seen.Add(t.otherId)).ToList();
            var shared = c.friends.Where(t => t.kind == TieKind.Shared && seen.Add(t.otherId)).ToList();
            list.AddRange(shared.Take(SharedShown));
            more = Mathf.Max(0, shared.Count - SharedShown);
            return list;
        }

        void BuildFamily(PersonCard c, List<PersonTie> kin)
        {
            if (c.alive && RenameOpen) BuildRenameRow(c); // #575: the open field leads the tab (the card folds to it, #584)
            if (c.memorial != null)
            {
                var m = c.memorial;
                var box = Section("person-card-memorial");
                box.Add(Body($"Died in year {m.diedYear}, aged {m.ageAtDeath}{(m.diedInOffice ? ", still in office" : "")}."));
                var note = new List<string>();
                if (m.legendReasons.Count > 0) note.Add("A legend of the box: " + string.Join(", ", m.legendReasons) + ".");
                if (m.rememberedBy.Count > 0) // a line, not faces: the groups below hold the faces
                {
                    var names = m.rememberedBy.Select(t => t.otherName.Split(' ')[0]).ToList();
                    if (names.Distinct().Count() < names.Count) names = m.rememberedBy.Select(t => t.otherName).ToList(); // two Tildas: full names
                    string who = names.Count == 1 ? names[0] : string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
                    note.Add("Remembered by " + who + ".");
                }
                if (note.Count > 0) box.Add(Note(string.Join(" ", note)));
            }
            var partners = kin.Where(t => t.kind == TieKind.Partner).ToList();
            if (partners.Count > 0)
            {
                var g = Group("person-card-partner", "PARTNER");
                foreach (var t in partners) RelationRow(g, t, true);
            }
            KinGroup("person-card-parents", "PARENTS", kin.Where(t => t.kind == TieKind.Parent).ToList());
            KinGroup("person-card-children", "CHILDREN", kin.Where(t => t.kind == TieKind.Child).ToList());
            KinGroup("person-card-siblings", "SIBLINGS", kin.Where(t => t.kind == TieKind.Sibling).ToList());
            if (kin.Count == 0) // question 35: the sheet is never half empty, because a story follows
            {
                var story = c.bestStories.FirstOrDefault() ?? c.recentStories.FirstOrDefault();
                var s = Section("person-card-family-story");
                if (story != null) StoryRow(s, "person-card-family-story-0", story);
                else s.Add(Note(NoStories));
            }
            var sim = Sim;
            if (sim != null && BookView.Instance != null && sim.FamilyTreeRootOf(c.id) >= 0)
            {
                int id = c.id;
                var link = new Button(() => { UiSound.Play(UiRole.Open); OpenTree(id); }) { name = "person-card-tree" };
                link.RemoveFromClassList(Button.ussClassName);
                link.AddToClassList("pc-tree-link");
                link.AddToClassList(GlassScroll.RowClass);
                var words = new Label("See the whole line in History · Family tree") { pickingMode = PickingMode.Ignore };
                words.AddToClassList("type-note");
                words.AddToClassList("pc-tree-words");
                link.Add(words);
                link.Add(new GlassIcon("next", "kg-icon--small", "pc-tree-mark"));
                body.Add(link);
            }
            if (c.alive && !RenameOpen) BuildRenameRow(c); // #575
        }

        void BuildFriends(List<PersonTie> rows, int more)
        {
            var g = Section("person-card-friends");
            foreach (var t in rows) RelationRow(g, t, false);
            if (more > 0) g.Add(Note($"{CountWord(more)} more {(more == 1 ? "is" : "are")} often in their stories."));
            if (rows.Count == 0 && more == 0) g.Add(Note("No friends or rivals yet."));
        }

        void BuildStory(PersonCard c)
        {
            if (c.quote != null && !string.IsNullOrEmpty(c.quote.text))
            {
                var q = Para($"“{c.quote.text}”", "type-quote", 14f, 1.3f);
                q.name = "person-card-quote";
                body.Add(q);
            }
            if (!string.IsNullOrEmpty(c.frailLine)) // #790: an elder in their last days, said softly
            {
                var f = Note(c.frailLine);
                f.name = "person-card-frail";
                body.Add(f);
            }
            if (!string.IsNullOrEmpty(c.keeperLine)) // #371: the Keeper's hand on this person
            {
                var k = Note(c.keeperLine);
                k.name = "person-card-keeper";
                body.Add(k);
            }
            if (c.role != null || c.terms.Count > 0)
            {
                var r = Section("person-card-roles");
                if (c.role != null)
                    r.Add(Body(Cap(c.role) + $" since year {c.roleSinceYear}" + (c.termEndsYear > 0 ? $", next vote in year {c.termEndsYear}" : "")));
                foreach (var t in c.terms.Where(x => x.toYear >= 0))
                    r.Add(Note($"{Cap(t.role)}, years {t.fromYear}–{t.toYear}"));
            }
            if (c.relics.Count > 0)
            {
                var rl = Section("person-card-relics");
                foreach (var r in c.relics) rl.Add(Body($"{r.name}. {r.label}"));
            }
            var head = new VisualElement { name = "person-card-story-head", pickingMode = PickingMode.Ignore };
            head.AddToClassList("pc-group-head-row");
            head.AddToClassList(GlassScroll.RowClass);
            var title = new Label("THEIR STORY") { pickingMode = PickingMode.Ignore };
            title.AddToClassList("type-small-head");
            title.AddToClassList("pc-group-head");
            head.Add(title);
            if (c.timeline.Any(x => x.toldMost))
            {
                head.Add(new GlassIcon("star", "kg-icon--small", "pc-star"));
                var told = new Label("told most") { pickingMode = PickingMode.Ignore };
                told.AddToClassList("type-note");
                told.AddToClassList("pc-told");
                head.Add(told);
            }
            body.Add(head);
            var line = Section("person-card-stories");
            line.AddToClassList("pc-tl");
            if (c.timeline.Count == 0) line.Add(Note(NoStories));
            int i = 0;
            foreach (var st in c.timeline) TimelineRow(line, "person-card-story-" + i++, st);
        }

        static string CountWord(int n) => n switch { 1 => "One", 2 => "Two", 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", 7 => "Seven", 8 => "Eight", 9 => "Nine", _ => n.ToString() };

        /// <summary>A group's small heading; its faces follow.</summary>
        VisualElement Group(string name, string head)
        {
            var g = Section(name);
            var h = new Label(head) { pickingMode = PickingMode.Ignore };
            h.AddToClassList("type-small-head");
            h.AddToClassList("pc-group-head");
            h.AddToClassList(GlassScroll.RowClass);
            g.Add(h);
            return g;
        }

        /// <summary>Parents, children or siblings: a row of faces, each with the first name and the tie under it; a tap opens their card.</summary>
        void KinGroup(string name, string head, List<PersonTie> ties)
        {
            if (ties.Count == 0) return;
            var g = Group(name, head);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("pc-kins");
            foreach (var t in ties)
            {
                int id = t.otherId;
                var b = new Button(() => { UiSound.Play(UiRole.Tap); Open(id, true); }) { name = "person-card-tie-" + id };
                b.RemoveFromClassList(Button.ussClassName);
                b.AddToClassList("pc-kin");
                b.AddToClassList(GlassScroll.RowClass);
                b.Add(Doll(t.otherName, t.otherAlive));
                var n = new Label(t.otherName.Split(' ')[0]) { pickingMode = PickingMode.Ignore };
                n.AddToClassList("type-note");
                n.AddToClassList("pc-kin-name");
                b.Add(n);
                var k = new Label(t.label) { pickingMode = PickingMode.Ignore };
                k.AddToClassList("pc-kin-note");
                b.Add(k);
                row.Add(b);
            }
            g.Add(row);
        }

        /// <summary>A face: the living in colour with a moss dot, the dead in timber with a small stone (tree A's marks, on the card too).</summary>
        public static GlassPortrait Doll(string name, bool alive)
        {
            var p = new GlassPortrait(name) { pickingMode = PickingMode.Ignore };
            p.AddToClassList("kg-portrait--chip");
            p.AddToClassList("pc-doll");
            if (!alive) p.AddToClassList("kg-portrait--gone");
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.AddToClassList(alive ? "pc-alive" : "pc-stone");
            p.Add(mark);
            return p;
        }

        /// <summary>One relation with its one line: the face and the name open their card, the tag says the tie, Show me plays the line.
        /// <paramref name="span"/>: a partner who has died says their years first.</summary>
        void RelationRow(VisualElement parent, PersonTie t, bool span)
        {
            int id = t.otherId;
            var row = new VisualElement { name = "person-card-rel-" + id, pickingMode = PickingMode.Ignore };
            row.AddToClassList("pc-rel");
            row.AddToClassList(GlassScroll.RowClass);
            var who = new Button(() => { UiSound.Play(UiRole.Tap); Open(id, true); }) { name = "person-card-tie-" + id };
            who.RemoveFromClassList(Button.ussClassName);
            who.AddToClassList("pc-rel-who");
            who.Add(Doll(t.otherName, t.otherAlive));
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("pc-rel-words");
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.AddToClassList("pc-rel-top");
            var name = new Label(t.otherName.Split(' ')[0]) { pickingMode = PickingMode.Ignore };
            name.AddToClassList("type-body");
            name.AddToClassList("pc-rel-name");
            top.Add(name);
            var tag = new Label(t.label) { pickingMode = PickingMode.Ignore };
            tag.AddToClassList("pc-tag");
            if (t.kind == TieKind.Rival) tag.AddToClassList("pc-tag--rival");
            top.Add(tag);
            words.Add(top);
            string said = t.story != null ? $"Year {t.story.year}. {OneLine(t.story)}" : "";
            if (span && !t.otherAlive && Sim?.FindNotable(id) is Notable o && o.diedMonth >= 0)
                said = $"Years {SimCore.YearNo(o.bornMonth)}–{SimCore.YearNo(o.diedMonth)}." + (t.story != null ? " " + OneLine(t.story) : "");
            if (said.Length > 0)
            {
                var line = Para(said, "type-note", 13f, 1.3f);
                line.AddToClassList("pc-rel-line");
                words.Add(line);
            }
            who.Add(words);
            row.Add(who);
            if (t.story != null)
            {
                int entry = t.story.entryId;
                row.Add(new GlassButton("Show me", () => ShowMe(entry), ButtonKind.Secondary, UiRole.ShowMe) { name = "person-card-tie-" + id + "-show", Compact = true });
            }
            parent.Add(row);
        }

        /// <summary>The headline, or the whole line where the headline had to be cut (as the book does).</summary>
        static string OneLine(PersonStory st) =>
            string.IsNullOrEmpty(st.headline) || st.headline.EndsWith("…") || st.headline.EndsWith("...") ? st.text : st.headline;

        /// <summary>One story on the timeline: a dot on the line (filled for the most told), the year, the words, Show me.</summary>
        void TimelineRow(VisualElement parent, string name, PersonStory st)
        {
            var row = new VisualElement { name = name };
            row.AddToClassList("pc-tl-row");
            row.AddToClassList(GlassScroll.RowClass);
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            dot.AddToClassList("pc-tl-dot");
            if (st.toldMost) dot.AddToClassList("pc-tl-dot--best");
            row.Add(dot);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("pc-story-text");
            var year = new VisualElement { pickingMode = PickingMode.Ignore };
            year.AddToClassList("pc-tl-year-row");
            var y = new Label($"Year {st.year}") { pickingMode = PickingMode.Ignore };
            y.AddToClassList("pc-tl-year");
            year.Add(y);
            if (st.toldMost)
            {
                year.Add(new GlassIcon("star", "kg-icon--small", "pc-star"));
                var often = new Label("told often") { pickingMode = PickingMode.Ignore };
                often.AddToClassList("pc-tl-year");
                often.AddToClassList("pc-told");
                year.Add(often);
            }
            words.Add(year);
            words.Add(Para(st.text, "type-sub", 14f, 1.3f));
            row.Add(words);
            int entryId = st.entryId;
            row.Add(new GlassButton("Show me", () => ShowMe(entryId), ButtonKind.Secondary, UiRole.ShowMe) { name = name + "-show", Compact = true });
            parent.Add(row);
        }

        /// <summary>#774: the Family tab's link: the book's tree page of this person's family, with them ringed.</summary>
        public bool OpenTree(int notableId)
        {
            var sim = Sim;
            var book = BookView.Instance;
            if (sim == null || book == null) return false;
            int root = sim.FamilyTreeRootOf(notableId);
            return root >= 0 && book.OpenAtTree(root, notableId, null, notableId); // #804: the book's X comes back to this card
        }

        const string NoStories = "Nothing told about them yet.";

        /// <summary>One story with Show me (the Family tab's story when there is no family to show).</summary>
        void StoryRow(VisualElement parent, string name, PersonStory st)
        {
            var row = new VisualElement { name = name };
            row.AddToClassList("pc-story");
            row.AddToClassList(GlassScroll.RowClass);
            var tx = Para($"Year {st.year}. {st.text}", "type-sub", 14f, 1.3f);
            tx.AddToClassList("pc-story-text");
            row.Add(tx);
            int entryId = st.entryId;
            row.Add(new GlassButton("Show me", () => ShowMe(entryId), ButtonKind.Secondary, UiRole.ShowMe) { name = name + "-show", Compact = true });
            parent.Add(row);
        }

        VisualElement Section(string name)
        {
            var s = new VisualElement { name = name };
            body.Add(s);
            return s;
        }

        void ShowMe(int entryId)
        {
            var sim = Sim;
            var d = ShowMeDirector.Instance;
            var e = sim?.State.chronicle.FirstOrDefault(x => x.id == entryId);
            if (d == null || e == null) return;
            if (d.Show(e) != null) showMeFromCard = true;
            else GameHud.Instance?.Toast("That happened somewhere the camera can't go.", 2.5f);
        }

        static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        static Label Body(string s) => Para(s, "type-body", 15f, 1.35f);
        static Label Note(string s) => Para(s, "type-note", 13f, 1.3f);

        /// <summary>A paragraph at its type's px line height (spec §1): the tag, because USS has no such property.</summary>
        static Label Para(string s, string type, float pt, float ratio)
        {
            var l = new Label(GlassType.Lines(s, pt, ratio)) { pickingMode = PickingMode.Ignore, enableRichText = true };
            l.AddToClassList(type);
            l.AddToClassList("pc-line");
            l.AddToClassList(GlassScroll.RowClass);
            return l;
        }

        // ================================================================== debug (the debug panel, `script eval`)
        public static string DebugOpen(int notableId)
        {
            var v = Instance;
            if (v == null) return "no person card";
            return v.Open(notableId, true) ? "card: " + v.Card.fullName : "no notable #" + notableId;
        }

        /// <summary>Debug: the small card of the first crowd person on view (#148).</summary>
        public static string DebugOpenCrowd()
        {
            var v = Instance;
            var pv = PeopleView.Find();
            if (v == null || pv == null) return "no person card";
            pv.CrowdShown(v.shownCrowd);
            return v.shownCrowd.Count > 0 && v.OpenCrowd(v.shownCrowd[0].crowdIndex, true) ? "crowd card: " + v.Crowd.name : "nobody in the crowd on view";
        }

        /// <summary>Shows a tab. The tabs stand on the tall card only (#674), so it expands first, Family included (#774).</summary>
        public void ShowTab(CardTab tab) { if (!IsOpen) return; SetExpanded(true); tabs.Select((int)tab); }

        /// <summary>Debug: the open card's next tab (Family, Friends, Story).</summary>
        public static string DebugNextTab()
        {
            var v = Instance;
            if (v == null || !v.IsOpen) return "open a card first";
            v.ShowTab((CardTab)(((int)v.Tab + 1) % 3));
            return "card tab: " + v.Tab;
        }

        /// <summary>Debug: open the first living notable's card, then camera mode: the camera follows their doll (#70).</summary>
        public static string DebugFollowInCameraMode()
        {
            var v = Instance; var sim = Sim; var hud = GameHud.Instance;
            if (v == null || sim == null || hud == null) return "no person card";
            var n = sim.Pinned != null && sim.Pinned.alive ? sim.Pinned : sim.State.notables.Find(x => x.alive);
            if (n == null || !v.Open(n.id, false)) return "nobody to follow";
            hud.SetCameraMode(true);
            return "camera mode follows " + n.FullName;
        }

        public static string DebugPin(int notableId)
        {
            var sim = Sim;
            if (sim == null) return "no sim";
            if (notableId < 0) { sim.Unpin(); return "unpinned"; }
            return sim.Pin(notableId) ? "pinned " + sim.FindNotable(notableId)?.FullName : "can't pin #" + notableId;
        }

        public static string Status()
        {
            var v = Instance; var sim = Sim;
            if (v == null || sim == null) return "person card: not running";
            return $"card: {(v.IsOpen ? v.Card?.fullName : v.CrowdOpen ? v.Crowd.name + " (crowd)" : "closed")} · lines {v.LinesDrawn} · pin {(sim.Pinned != null ? sim.Pinned.FullName : "none")}{(v.PinTagShown ? " (tag shown)" : "")}";
        }
    }
}
