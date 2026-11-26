using HarmonyLib;
using HitsoundTweaks.Configuration;
using SiraUtil.Affinity;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;

namespace HitsoundTweaks.HarmonyPatches;

/*
 * This patch allows you to configure the range used for the randomized pitch of hitsounds
 * Also fixes a bug in the game where the sfxLatency is incorrectly scaled by pitch
 */
internal class NoteCutSoundEffect_Random_Pitch_Patch : IAffinity
{
    private readonly PluginConfig config;

    private NoteCutSoundEffect_Random_Pitch_Patch(PluginConfig config)
    {
        this.config = config;
    }

#if LEGATO_BEFORE_MULTIPLAYER
    [AffinityTranspiler]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    [AffinityPatch(typeof(NoteCutSoundEffect), "NoteWasCut")]
    private IEnumerable<CodeInstruction> PreserveSourcePitch(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
        var source = AccessTools.Field(typeof(NoteCutSoundEffect), "_audioSource");
        var pitchGetter = AccessTools.PropertyGetter(typeof(AudioSource), nameof(AudioSource.pitch));
        var pitchSetter = AccessTools.PropertySetter(typeof(AudioSource), nameof(AudioSource.pitch));
        var randomRange = AccessTools.Method(typeof(Random), nameof(Random.Range), new[] { typeof(float), typeof(float) });

        for (int i = 2; i < code.Count - 1; i++)
        {
            if (code[i + 1].opcode != OpCodes.Callvirt || !Equals(code[i + 1].operand, pitchSetter))
                continue;

            if (code[i].opcode == OpCodes.Ldc_R4 && Equals(code[i].operand, 1f) &&
                code[i - 1].opcode == OpCodes.Ldfld && Equals(code[i - 1].operand, source) &&
                code[i - 2].opcode == OpCodes.Ldarg_0)
            {
                ReplaceInstruction(code[i - 2], OpCodes.Nop);
                ReplaceInstruction(code[i - 1], OpCodes.Nop);
                ReplaceInstruction(code[i], OpCodes.Nop);
                ReplaceInstruction(code[i + 1], OpCodes.Nop);
                break;
            }

            if (code[i].opcode == OpCodes.Call && Equals(code[i].operand, randomRange) &&
                code[i - 1].opcode == OpCodes.Ldc_R4 && Equals(code[i - 1].operand, 1.2f) &&
                code[i - 2].opcode == OpCodes.Ldc_R4 && Equals(code[i - 2].operand, 0.9f))
            {
                ReplaceInstruction(code[i - 2], OpCodes.Dup);
                ReplaceInstruction(code[i - 1], OpCodes.Nop);
                ReplaceInstruction(code[i], OpCodes.Callvirt, pitchGetter);
                break;
            }
        }

        return code;
    }

    private static void ReplaceInstruction(CodeInstruction instruction, OpCode opcode, object operand = null)
    {
        instruction.opcode = opcode;
        instruction.operand = operand;
    }

    [AffinityPrefix]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    private void Prefix(ref float aheadTime, AudioSource ____audioSource)
    {
        const float hitsoundAlignOffset = 0.185f;
        var randomPitch = Mathf.Max(0.01f, Random.Range(config.RandomPitchMin, config.RandomPitchMax));
        var sfxLatency = config.EnableSpatialization ? aheadTime - hitsoundAlignOffset : 0f;
        ____audioSource.pitch = randomPitch;
        aheadTime = hitsoundAlignOffset / randomPitch + sfxLatency;
    }
#else
    [AffinityTranspiler]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    private IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);

        // remove randomized pitch assignment
        for (int i = 0; i < code.Count - 4; i++)
        {
            if (code[i + 4].opcode == OpCodes.Stfld && (FieldInfo)code[i + 4].operand == AccessTools.Field(typeof(NoteCutSoundEffect), "_pitch"))
            {
                // don't want to deal with fixing branches, so just replace it with NOPs
                for (int j = 0; j < 5; j++)
                {
                    code[i + j].opcode = OpCodes.Nop;
                }
                break;
            }
        }

        return code;
    }

    [AffinityPrefix]
    [AffinityPatch(typeof(NoteCutSoundEffect), nameof(NoteCutSoundEffect.Init))]
    private void Prefix(ref float aheadTime, ref float ____pitch)
    {
        // generate random pitch in the desired range
        var randomPitch = Random.Range(config.RandomPitchMin, config.RandomPitchMax);

        // fix broken pitch correction for hitsound alignment
        // - the game scales both the alignment offset and the sfx latency combined, while it should only scale the alignment offset
        const float hitsoundAlignOffset = 0.185f;
        var sfxLatency = config.EnableSpatialization ? aheadTime - hitsoundAlignOffset : 0f;
        ____pitch = randomPitch;
        aheadTime = (hitsoundAlignOffset / randomPitch + sfxLatency) * randomPitch;
    }
#endif
}
