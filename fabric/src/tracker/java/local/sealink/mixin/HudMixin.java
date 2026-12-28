package local.sealink.mixin;

import local.sealink.FabricLink;
import net.minecraft.client.DeltaTracker;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.Gui;
import net.minecraft.client.gui.GuiGraphics;
import net.minecraft.network.chat.Component;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(Gui.class)
abstract class HudMixin {
    @Inject(method = {"render", "method_1753"}, at = @At("RETURN"), remap = false)
    private void sealinkMain$render(GuiGraphics graphics, DeltaTracker delta, CallbackInfo ci) {
        Component text = FabricLink.INSTANCE.hud();
        if (text == null) return;
        var font = Minecraft.getInstance().font;
        graphics.fill(4, 4, font.width(text) + 14, 10 + font.lineHeight, 0xD0211B12);
        graphics.fill(4, 4, 6, 10 + font.lineHeight, 0xFFFFBA43);
        graphics.drawString(font, text, 10, 7, 0xFFFFD989);
    }
}
