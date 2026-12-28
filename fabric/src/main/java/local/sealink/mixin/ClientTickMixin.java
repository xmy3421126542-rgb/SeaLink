package local.sealink.mixin;

import local.sealink.FabricLink;
import net.minecraft.client.Minecraft;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(Minecraft.class)
abstract class ClientTickMixin {
    // The first selector is Mojang's development name, the second is Fabric's runtime name.
    @Inject(method = {"tick()V", "method_1574()V"}, at = @At("RETURN"), remap = false)
    private void sealinkMain$poll(CallbackInfo ci) {
        FabricLink.INSTANCE.poll();
    }
}
