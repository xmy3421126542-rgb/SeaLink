package local.sealink.mixin;

import local.sealink.FabricLink;
import net.minecraft.client.player.ClientInput;
import net.minecraft.client.player.KeyboardInput;
import net.minecraft.world.entity.player.Input;
import net.minecraft.world.phys.Vec2;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(KeyboardInput.class)
abstract class MovementMixin extends ClientInput {
    @Inject(method = {"tick()V", "method_3129()V"}, at = @At("RETURN"), remap = false)
    private void sealinkMain$move(CallbackInfo ci) {
        String direction = FabricLink.INSTANCE.movement(this);
        if (direction == null) return;
        keyPresses = new Input(direction.equals("forward"), direction.equals("back"),
                direction.equals("left"), direction.equals("right"),
                direction.equals("jump"), false, false);
        float x = keyPresses.left() ? 1 : keyPresses.right() ? -1 : 0;
        float y = keyPresses.forward() ? 1 : keyPresses.backward() ? -1 : 0;
        moveVector = new Vec2(x, y);
    }
}
