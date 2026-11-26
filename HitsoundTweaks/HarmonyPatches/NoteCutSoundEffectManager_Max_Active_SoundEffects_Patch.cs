using HarmonyLib;
using SiraUtil.Affinity;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace HitsoundTweaks.HarmonyPatches;

/*
 * The game has a built in check to end playing hitsounds early if the number of playing sounds exceeds a certain value
 * By default, this value is higher than the number of virtual voices, making it effectively do nothing
 * When the number of virtual voices is raised, this check becomes relevant again, and the threshold needs to be changed
 */
internal class NoteCutSoundEffectManager_Max_Active_SoundEffects_Patch : IAffinity
{
    [AffinityTranspiler]
    [AffinityPatch(typeof(NoteCutSoundEffectManager), Legato.Audio.HitsoundMethods.SpawnEffect)]
    private IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var code = new List<CodeInstruction>(instructions);
#if LEGATO_BEFORE_MULTIPLAYER
        var count = AccessTools.PropertyGetter(typeof(HashSet<NoteCutSoundEffect>), "Count");
        for (int i = 0; i + 1 < code.Count; i++)
        {
            if (!code[i].Calls(count) || code[i + 1].opcode != OpCodes.Ldc_I4_S || System.Convert.ToInt32(code[i + 1].operand) != 64) continue;
            code[i + 1].opcode = OpCodes.Ldc_I4;
            code[i + 1].operand = int.MaxValue;
            break;
        }
#else

        for (int i = 0; i < code.Count - 1; i++)
        {
            if (code[i].opcode == OpCodes.Callvirt && (MethodInfo)code[i].operand == AccessTools.PropertyGetter(typeof(List<NoteCutSoundEffect>), "Count"))
            {
                // I cannot actually set the value to >127 because it's only 8 bit integer
                // so set it to 0 and flip the comparison instead to disable the check
                code[i + 1].operand = 0;
                code[i + 2].opcode = OpCodes.Bge_S;
                break;
            }
        }
#endif
        return code;
    }
}
