package local.sealink.mixin;

import local.sealink.FabricLink;
import net.minecraft.client.KeyboardHandler;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(KeyboardHandler.class)
abstract class KeyboardMixin {
    @Inject(method = {"keyPress(JIIII)V", "method_1466(JIIII)V"}, at = @At("HEAD"), remap = false)
    private void sealinkMain$key(long window, int key, int scanCode, int action, int modifiers, CallbackInfo ci) {
        FabricLink.INSTANCE.pressed(window, key, action, modifiers);
    }
}
