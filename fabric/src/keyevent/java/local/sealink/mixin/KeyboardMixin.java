package local.sealink.mixin;

import local.sealink.FabricLink;
import net.minecraft.client.KeyboardHandler;
import net.minecraft.client.input.KeyEvent;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(KeyboardHandler.class)
abstract class KeyboardMixin {
    @Inject(method = {"keyPress", "method_1466"}, at = @At("HEAD"), remap = false)
    private void sealinkMain$key(long window, int action, KeyEvent event, CallbackInfo ci) {
        FabricLink.INSTANCE.pressed(window, event.key(), action, event.modifiers());
    }
}
