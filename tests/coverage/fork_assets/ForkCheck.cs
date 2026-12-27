// This plugin checks the baked hierarchy, not just whether NDMF was called.
using System;
using System.Linq;
using nadena.dev.ndmf;
using UnityEngine;

[assembly: ExportsPlugin(typeof(ForkCheck))]
[RunsOnAllPlatforms]
public class ForkCheck : Plugin<ForkCheck>
{
    public override string QualifiedName => "test.uchinoko.bake";
    public override string DisplayName => "Uchinoko bake check";

    protected override void Configure()
    {
        InPhase(BuildPhase.Optimizing).Run("Check fork accessory", ctx => {
            var root = ctx.AvatarRootObject;
            var head = root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var hat = root.GetComponentsInChildren<Transform>().Single(t => t.name == "ForkHat");
            if (hat.parent != head || root.GetComponentInChildren<ForkForeignTag>(true))
                throw new InvalidOperationException("Bone proxy or component stripping failed");
            if (Vector3.Distance(hat.position - head.position, Vector3.up * .205f) > .001f)
                throw new InvalidOperationException("Accessory moved away from the head");
            Debug.Log("FORK_MA_HEAD_OK");
        });
    }
}
