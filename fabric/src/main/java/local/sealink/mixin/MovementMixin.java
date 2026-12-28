package local.sealink.mixin;

import local.sealink.FabricLink;
import net.minecraft.client.player.Input;
import net.minecraft.client.player.KeyboardInput;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(KeyboardInput.class)
abstract class MovementMixin {
    @Inject(method = {"tick(ZF)V", "method_3129(ZF)V"}, at = @At("RETURN"), remap = false)
    private void sealinkMain$move(CallbackInfo ci) {
        FabricLink.INSTANCE.input((Input) (Object) this);
    }
}
