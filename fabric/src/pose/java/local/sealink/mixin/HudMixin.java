package local.sealink.mixin;

import com.mojang.blaze3d.vertex.PoseStack;
import local.sealink.FabricLink;
import net.minecraft.client.Minecraft;
import net.minecraft.client.gui.Gui;
import net.minecraft.client.gui.GuiComponent;
import net.minecraft.network.chat.Component;
import org.spongepowered.asm.mixin.Mixin;
import org.spongepowered.asm.mixin.injection.At;
import org.spongepowered.asm.mixin.injection.Inject;
import org.spongepowered.asm.mixin.injection.callback.CallbackInfo;

@Mixin(Gui.class)
abstract class HudMixin {
    @Inject(method = {"render", "method_1753"}, at = @At("RETURN"), remap = false)
    private void sealinkMain$render(PoseStack graphics, float partialTick, CallbackInfo ci) {
        Component text = FabricLink.INSTANCE.hud();
        if (text == null) return;
        var font = Minecraft.getInstance().font;
        GuiComponent.fill(graphics, 4, 4, font.width(text) + 14, 10 + font.lineHeight, 0xD0211B12);
        GuiComponent.fill(graphics, 4, 4, 6, 10 + font.lineHeight, 0xFFFFBA43);
        GuiComponent.drawString(graphics, font, text, 10, 7, 0xFFFFD989);
    }
}
