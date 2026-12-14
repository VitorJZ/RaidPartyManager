using System;
using System.Collections.Generic;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class TavernStage : ServiceStage
    {
        private static readonly Color Wood = new Color32(94, 53, 31, 255);
        private static readonly Color Trim = new Color32(172, 109, 52, 255);
        private static readonly Color[] Felt = { new Color32(44, 110, 89, 255), new Color32(130, 49, 61, 255) };
        private static readonly float[] TableX = { -2.66f, 2.66f };
        private const float TableZ = -1.55f, FeltHeight = 1.12f, DealerZ = .04f;
        private static readonly float[] OpponentX = { -1.30f, 0, 1.30f };
        private readonly MeshRenderer[] guests = new MeshRenderer[TavernHoldem.SeatCount - 1];
        private readonly Material[] guestPaint = new Material[TavernHoldem.SeatCount - 1];
        private readonly bool[] guestUsesSheet = new bool[TavernHoldem.SeatCount - 1];
        private int lastGuestFrame = -1;
        private readonly MeshRenderer dealer;
        private readonly Material dealerPaint;
        private readonly List<MeshRenderer> dealt = new();
        private readonly TavernCardFaces faces = new();
        private float amount, wideAspect;
        private Vector3 wideEye;
        private Quaternion wideAngle;
        private Matrix4x4 wideLens;
        private TavernGame? selected;
        private int table;

        internal bool Framed => selected.HasValue ? amount >= 1 : amount <= 0;

        internal TavernStage(Transform owner, VisualElement view, ServiceStageArt art, AdventureRun run,
            EncounterData content, IReadOnlyList<CharacterDefinition> opponents)
            : base(owner, view, art, run.InCapital ? StageLighting.Clockwork(StageVenue.Interior) :
                StageLighting.For(run.InGraveyard || run.InBloodMoon, StageVenue.Interior))
        {
            HangBackdrop("Tavern backcloth", SceneryFlipbook.Illustration("TavernInterior") ?? art.marketHall);
            Deck(art.guildParquet, new Vector2(3.0f, 1.92f), new Color(.73f, .63f, .54f));
            for (int i = 0; i < TableX.Length; i++)
                BuildTable(i);
            for (int i = 0; i < opponents.Count; i++)
                SeatGuest(i, opponents[i], content);

            var portrait = Resources.Load<Texture2D>("Tavern/StorytellerDealer");
            if (portrait != null)
            {
                const float height = 2.36f;
                dealer = Flat("Storyteller dealer", new Vector3(0, height / 2, DealerZ), height * portrait.width / portrait.height,
                    height, portrait);
                // Scene transitions can unload textures referenced only by a property block.
                dealerPaint = new Material(dealer.sharedMaterial) { mainTexture = portrait };
                dealer.sharedMaterial = dealerPaint;
                ScenePuppet.Bind(dealer, SceneRole.Teller, dealer: portrait);
                Dressing.Cast[dealer] = new DockSet.Player(false);
            }
            CaptureWide();
        }

        private void BuildTable(int index)
        {
            float x = TableX[index];
            float width = index == 0 ? 3.65f : 4.05f;
            float depth = index == 0 ? 2.24f : 2.34f;
            string name = index == 0 ? "Blackjack table" : "Holdem table";
            int first = stage.childCount;
            Cylinder(name, new Vector3(x, 1.05f, TableZ), new Vector3(width, .12f, depth), art.timber, Wood);
            Cylinder("Carved apron", new Vector3(x, .94f, TableZ), new Vector3(width * .94f, .18f, depth * .94f), art.timber, Wood);
            Cylinder("Brass inlay", new Vector3(x, 1.115f, TableZ), new Vector3(width * .93f, .035f, depth * .90f), null, Trim);
            Cylinder("Inlaid felt", new Vector3(x, FeltHeight, TableZ), new Vector3(width * .89f, .026f, depth * .84f), null, Felt[index]);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Turned table leg", new Vector3(x + side * width * .28f, .48f, TableZ - .35f),
                    new Vector3(.23f, .96f, .23f), art.timber, Wood);
                Box("Rear table leg", new Vector3(x + side * width * .28f, .48f, TableZ + .38f),
                    new Vector3(.19f, .96f, .19f), art.timber, Wood);
            }
            for (int i = first; i < stage.childCount; i++)
                Dressing.Hinges[stage.GetChild(i).GetComponent<MeshRenderer>()] = new Vector2(x, TableZ);
            Shadow(new Vector3(x, 0, TableZ), width * 1.1f, depth * 1.18f);
            Stool(x, TableZ - 1.54f, Felt[index]);
            if (index == 1)
                for (int i = 0; i < OpponentX.Length; i++)
                    Stool(x + OpponentX[i], GuestZ(i), Felt[index]);
        }

        private static float GuestZ(int index) => index == 1 ? .15f : -.13f;

        private void SeatGuest(int index, CharacterDefinition character, EncounterData content)
        {
            var sheet = content.CampSpriteFor(character.Id);
            var idle = sheet ?? content.BattleSpriteFor(character.Id);
            var image = idle ?? content.PortraitFor(character.Id);
            if (image == null) return;
            guestUsesSheet[index] = idle != null;
            float height = sheet != null ? 1.83f : 1.62f;
            float width = idle != null ? height : height * image.width / image.height;
            var position = new Vector3(TableX[1] + OpponentX[index], sheet == null ? height / 2 : 1.14f, GuestZ(index));
            var actor = guests[index] = Flat($"Poker guest {index + 1}", position, index == 2 ? -width : width, height, image);
            var pigment = guestPaint[index] = new Material(actor.sharedMaterial) { mainTexture = image };
            actor.sharedMaterial = pigment;
            if (idle != null) SetFrame(actor, idle, AnimationCels.Count, index);
            if (sheet != null) ScenePuppet.Bind(actor, SceneRole.Seated);
            Dressing.Cast[actor] = new DockSet.Player(index > 0, content.BattleWalkFor(character.Id),
                content.BattleSpriteFor(character.Id), sheet != null, stageModel: character.Id);
        }

        private void Stool(float x, float z, Color cushion)
        {
            Cylinder("Seat rim", new Vector3(x, .52f, z), new Vector3(.66f, .13f, .65f), art.timber, Wood);
            Cylinder("Seat cushion", new Vector3(x, .60f, z), new Vector3(.59f, .10f, .58f), null, cushion);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Stool leg", new Vector3(x + side * .19f, .24f, z - .16f),
                    new Vector3(.10f, .48f, .10f), art.timber, Wood);
                Box("Stool leg", new Vector3(x + side * .19f, .24f, z + .16f),
                    new Vector3(.10f, .48f, .10f), art.timber, Wood);
            }
            Shadow(new Vector3(x, 0, z), .82f, .70f, .38f);
        }

        private MeshRenderer Cylinder(string name, Vector3 position, Vector3 size, Texture2D texture, Color tint) =>
            Shape(name, PrimitiveType.Cylinder, position, new Vector3(size.x, size.y / 2, size.z), texture, tint, Surface.Solid);

        internal void Aim(TavernGame? game)
        {
            selected = game;
            if (game.HasValue) table = (int)game.Value;
        }

        internal void Tick(float dt)
        {
            FrameCamera();
            if (wideAspect != camera.aspect) CaptureWide();
            float target = selected.HasValue ? 1 : 0;
            amount = RetroMode.Enabled ? target : Mathf.MoveTowards(amount, target, dt / .65f);
            float t = Mathf.SmoothStep(0, 1, amount);
            float x = TableX[table];
            float distance = Mathf.Max(0, 1.4f - camera.aspect) * 4.8f;
            float pan = table == 1 ? -.25f : 0;
            float push = table == 1 ? -7.30f : -6.90f;
            var eye = new Vector3(x + pan, 3.76f, push - distance);
            var angle = Quaternion.LookRotation(new Vector3(x + pan, 1.60f, -1.33f) - eye);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(wideEye, eye, t), Quaternion.Slerp(wideAngle, angle, t));
            var lens = wideLens;
            lens.m12 *= 1 - t;
            camera.projectionMatrix = lens;

            AnimateGuests();
            if (dealer == null) return;
            var mark = dealer.transform.localPosition;
            mark.x = (x + (table == 1 ? -2.3f : 0)) * t;
            mark.z = DealerZ + (table == 1 ? .70f * t : 0);
            mark.y = dealer.transform.localScale.y * .5f;
            dealer.transform.localPosition = mark;
        }

        private void AnimateGuests()
        {
            int frame = AnimationCels.Loop(Time.unscaledTime, 2.4);
            if (lastGuestFrame == frame) return;
            lastGuestFrame = frame;
            for (int i = 0; i < guests.Length; i++)
                if (guests[i] != null && guestUsesSheet[i])
                    SetFrame(guests[i], (Texture2D)guestPaint[i].mainTexture, AnimationCels.Count, (frame + i * 3) % AnimationCels.Count);
        }

        private void CaptureWide()
        {
            wideAspect = camera.aspect;
            wideEye = camera.transform.position;
            wideAngle = camera.transform.rotation;
            wideLens = camera.projectionMatrix;
        }

        internal void PlaceSeat(VisualElement button, int index)
        {
            float x = TableX[index];
            Pin(button, new Vector3(x - 1.65f, 1.57f, TableZ), new Vector3(x + 1.65f, .32f, TableZ - 1));
        }

        internal void Display(TavernGame? game, TavernGames games)
        {
            foreach (var card in dealt) UnityEngine.Object.Destroy(card.gameObject);
            dealt.Clear();
            if (game == TavernGame.Blackjack && games.Blackjack is { } blackjack)
            {
                LayCards(blackjack.VisibleDealer, blackjack.Result == TableResult.Playing ? 1 : 0, .44f);
                LayCards(blackjack.Player, 0, -.45f);
            }
            var holdem = game == TavernGame.Holdem ? games.Holdem : null;
            for (int i = 0; i < guests.Length; i++)
            {
                var other = holdem?.Opponent(i);
                if (guests[i] != null)
                {
                    guests[i].GetPropertyBlock(properties);
                    properties.SetColor("_Color", other is { Folded: true } ? new Color(.62f, .62f, .62f) : Color.white);
                    guests[i].SetPropertyBlock(properties);
                }
                if (other is { Folded: false } opponent)
                    LayCards(opponent.Revealed, opponent.Hand.HasValue ? 0 : 2, i == 1 ? .57f : .35f, OpponentX[i] * .83f);
            }
            if (holdem != null)
            {
                LayCards(holdem.Board, 0, 0);
                LayCards(holdem.Player, 0, -.55f);
            }
        }

        private void LayCards(IReadOnlyList<PlayingCard> cards, int hidden, float z, float offset = 0)
        {
            int count = cards.Count + hidden;
            for (int i = 0; i < count; i++)
            {
                float x = TableX[table] + offset + (i - (count - 1) * .5f) * Mathf.Min(.39f, 2.52f / Math.Max(1, count));
                var image = i < cards.Count ? faces.Face(cards[i]) : faces.Back;
                var card = Flat(i < cards.Count ? "Face-up card" : "Face-down card",
                    new Vector3(x, 1.148f + .0004f * i, TableZ + z), .30f, .45f, image, Surface.Solid);
                card.transform.localRotation = Quaternion.Euler(90, 0, 0);
                dealt.Add(card);
            }
        }

        public override void Dispose()
        {
            base.Dispose();
            if (dealerPaint != null) UnityEngine.Object.Destroy(dealerPaint);
            foreach (var pigment in guestPaint)
                if (pigment != null) UnityEngine.Object.Destroy(pigment);
            faces.Dispose();
        }
    }
}
