using UnityEngine;

namespace Kvartal.I13
{
    public partial class Bench
    {
        const float PlayerGloveRadius = .075f;
        const float PlayerHeadRadius = .147f;
        const int NpcPunchHand = 16;

        readonly Vector3[] duelTargetStart = new Vector3[Officer.Slots.Length];
        Vector3 duelLastHead, duelLastGuardHand;
        bool duelWasHolding;
        int duelResolvedPunch;
        float duelPreviousGuard;

        static float Extend(int age)
        {
            return age < 0 || age >= 26 ? 0 : Mathf.Clamp01(Mathf.Min(age / 10f, (26 - age) / 16f));
        }

        void Duel(Cmd cmd)
        {
            var difference = Flat(player.position - rig.Pos[0]);
            float distance = difference.magnitude;
            bool upright = rig.Pos[0].y > .7f && body.Support;
            bool defend = auto && !exchange ? (trial == 2 || trial == 3) && frame < 49
                : frame % 174 > 90 && frame % 174 < 137;

            if (frame == 0)
            {
                duelResolvedPunch = 0;
                duelWasHolding = false;
            }
            System.Array.Copy(rig.Pos, duelTargetStart, duelTargetStart.Length);
            duelPreviousGuard = guard;

            if (upright && distance > .855f && frame - npcStart > 27 && (!auto || trial != 1))
                origin += difference.normalized * Mathf.Min(distance - .85f, dt * 1.15f);
            guard = Mathf.MoveTowards(guard, upright && defend ? 1 : 0, dt * 9);
            if (upright && !defend && frame - lastAttack > 62 &&
                (((!auto || exchange) && distance < .94f) || (auto && trial == 3 && frame > 50)))
            {
                npcStart = lastAttack = frame;
                if (answer < 0)
                    answer = frame;
                if (auto)
                    trace += " attack@" + frame + "=" + NpcPunchHand + "#" + body.Part(NpcPunchHand);
            }
            attack = upright ? Extend(frame - npcStart) : 0;

            if (cmd.fire && !cmd.hold && frame - playerStart >= 27)
            {
                playerStart = frame;
                serial++;
                if (action < 0)
                    action = frame;
                if (auto)
                    trace += " swing@" + frame + "=" + serial;
            }
            glove.localPosition = Vector3.Lerp(
                cmd.hold ? new Vector3(-.12f, -.04f, .25f) : new Vector3(-.18f, -.16f, .34f),
                new Vector3(0, -.02f, .86f), Extend(frame - playerStart));
            guardHand.localPosition = cmd.hold ? new Vector3(.125f, -.04f, .25f) : new Vector3(.18f, -.16f, .34f);
        }

        void DuelReply(Cmd cmd)
        {
            Vector3 fist = glove.position;
            Vector3 head = view.transform.position;
            Vector3 rightHand = guardHand.position;
            Vector3 npcFist = rig.Pos[NpcPunchHand];

            // Both sweeps use the same previous and current tick poses, after the D2 rig has been posed.
            int playerAge = frame - playerStart;
            if (playerAge > 0 && playerAge <= 10 && duelResolvedPunch != serial)
                DuelPlayerContact(fist);

            int npcAge = frame - npcStart;
            if (npcAge > 0 && npcAge <= 12)
            {
                float headContact = P7DuelSweep.ContactTime(lastNpc, npcFist, duelLastHead, head,
                    rig.targets[NpcPunchHand].radius + PlayerHeadRadius);
                float guardContact = float.PositiveInfinity;
                if (cmd.hold)
                {
                    float radius = rig.targets[NpcPunchHand].radius + PlayerGloveRadius;
                    // Raising the hands snaps to the guard pose. Do not cast the snap from idle through the punch.
                    float leftContact = P7DuelSweep.ContactTime(lastNpc, npcFist,
                        duelWasHolding ? lastFist : fist, fist, radius);
                    float rightContact = P7DuelSweep.ContactTime(lastNpc, npcFist,
                        duelWasHolding ? duelLastGuardHand : rightHand, rightHand, radius);
                    guardContact = Mathf.Min(leftContact, rightContact);
                }

                if (gate.Accept(-npcStart - 1, Mathf.Min(headContact, guardContact) <= 1f))
                {
                    bool parry = guardContact <= headContact;
                    received++;
                    trace += (parry ? " parry@" : " reply@") + frame;
                    if (!parry)
                        pitch -= 2;
                }
            }

            lastFist = fist;
            lastNpc = npcFist;
            duelLastHead = head;
            duelLastGuardHand = rightHand;
            duelWasHolding = cmd.hold;
        }

        void DuelPlayerContact(Vector3 fist)
        {
            float first = float.PositiveInfinity;
            int target = -1;
            for (int i = 0; i < duelTargetStart.Length; i++)
            {
                float time = P7DuelSweep.ContactTime(lastFist, fist, duelTargetStart[i], rig.Pos[i],
                    PlayerGloveRadius + rig.targets[i].radius);
                if (time < first)
                {
                    first = time;
                    target = i;
                }
            }
            if (target < 0)
                return;

            bool block = Mathf.Lerp(duelPreviousGuard, guard, first) > .5f &&
                (target == 15 || target == 16 || target == 19 || target == 20);
            Mark(serial, target, view.transform.forward * (block ? 3f : 11f), block ? 0 : 12);
            duelResolvedPunch = serial;
            blocked |= block;
            if (auto && block)
                trace += " block@" + frame + "=" + serial;
        }
    }
}
