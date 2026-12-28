"""Generate the Forge adapters from the shared client implementation."""
import argparse
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

def generate(mc, target):
    old = mc in ('1.19','1.19.1','1.19.2')
    src = ROOT / 'src/main/java/local/sealink'
    text = (src / 'MainLink.java').read_text(encoding='utf8')
    def sub(a, b):
        nonlocal text
        if a not in text:
            raise ValueError(f'Adapter anchor missing: {a}')
        text = text.replace(a, b)
    sub('net.neoforged.neoforge.', 'net.minecraftforge.')
    sub('net.neoforged.bus.api.', 'net.minecraftforge.eventbus.api.')
    sub('net.neoforged.', 'net.minecraftforge.')
    sub('import net.minecraftforge.client.event.ClientTickEvent;', 'import net.minecraftforge.event.TickEvent;')
    sub('NeoForge', 'MinecraftForge')
    sub('"MinecraftForge"', '"Forge"')
    sub('"neoforge"', '"forge"')
    sub('@Mod(value = "sealinkmain", dist = Dist.CLIENT)\n', '')
    sub('public final class MainLink', 'final class MainLink')
    sub('    private void poll(ClientTickEvent.Post event) {', '    private void poll(TickEvent.ClientTickEvent event) {\n        if (event.phase != TickEvent.Phase.END) return;')
    text,n = re.subn(r'\.addListener\([\w.]+\.class, this::', '.addListener(this::', text)
    if n!=6:
        raise ValueError('Check Forge listener overloads')
    if not mc.startswith('1.21'):
        sub('ResourceLocation.parse(', 'new ResourceLocation(')
    if mc in ('1.20.6', '1.21', '1.21.1'):
        sub('TickEvent.ClientTickEvent event) {\n        if (event.phase != TickEvent.Phase.END) return;',
            'TickEvent.ClientTickEvent.Post event) {')
        if mc == '1.21':
            sub('RenderGuiEvent.Post', 'CustomizeGuiOverlayEvent.Chat')
            sub('event.RenderGuiEvent;', 'event.CustomizeGuiOverlayEvent;')
        else:
            sub('event.RenderGuiEvent;', 'event.AddGuiOverlayLayersEvent;')
            sub('MinecraftForge.EVENT_BUS.addListener(this::hud);', 'modBus.addListener(this::overlay);')
            layer = 'ResourceLocation.parse("sealinkmain:control")' if mc == '1.21.1' else 'new ResourceLocation("sealinkmain:control")'
            sub('private void hud(RenderGuiEvent.Post event) {',
                'private void overlay(AddGuiOverlayLayersEvent event) {\n'
                '        event.getLayeredDraw().add(' + layer + ', (graphics, delta) -> hud(graphics));\n'
                '    }\n\n    private void hud(net.minecraft.client.gui.GuiGraphics graphics) {')
            sub('        var graphics = event.getGuiGraphics();\n', '')
    if mc not in ('1.19.2','1.20.1'):
        sub('import net.minecraftforge.common.MinecraftForge;',
            'import net.minecraftforge.common.MinecraftForge;\nimport net.minecraftforge.client.extensions.IForgeKeyMapping;')
        sub('''return new KeyMapping("key.sealinkmain." + name, KeyConflictContext.IN_GAME,
                KeyModifier.CONTROL, InputConstants.Type.KEYSYM, code, "key.categories.sealinkmain");''',
            '''var key = new KeyMapping("key.sealinkmain." + name, InputConstants.Type.KEYSYM, code, "key.categories.sealinkmain");
        var forgeKey = (IForgeKeyMapping) key;
        forgeKey.setKeyConflictContext(KeyConflictContext.IN_GAME);
        forgeKey.setKeyModifierAndCode(KeyModifier.CONTROL, InputConstants.Type.KEYSYM.getOrCreate(code));
        return key;''')
        sub('mapping.isActiveAndMatches(key)', '((IForgeKeyMapping) mapping).isActiveAndMatches(key)')
        sub('mapping.getKeyModifier()', '((IForgeKeyMapping) mapping).getKeyModifier()')
    if old:
        sub('net.minecraft.core.registries.BuiltInRegistries', 'net.minecraft.core.Registry')
        sub('BuiltInRegistries.', 'Registry.')
    if mc.startswith('1.19'):
        sub('!support.canBeReplaced()', '!support.getMaterial().isReplaceable()')
        a = text.index('        var graphics = event.getGuiGraphics();')
        b = text.index('\n    }',a)
        text = text[:a]+'        m.font.drawShadow(event.getPoseStack(), text, 10, 7, 0xFFFFD989);'+text[b:]
    if mc == '1.19':
        sub('m.getConnection().sendCommand("setblock ', 'p.command("setblock ')
    elif old:
        sub('m.getConnection().sendCommand("setblock ', 'check(p.commandUnsigned("setblock ')
        sub('+ id + " keep");', '+ id + " keep"), "command declined");')
    dst=target/'local/sealink'
    dst.mkdir(parents=True,exist_ok=True)
    for fn in ['LocalAccess.java','Protocol.java']:
        (dst/fn).write_bytes((src/fn).read_bytes())
    (dst/'MainLink.java').write_text(text,encoding='utf-8')
    entry = '''package local.sealink;

import net.minecraftforge.api.distmarker.Dist;
import net.minecraftforge.fml.common.Mod;
import net.minecraftforge.fml.loading.FMLEnvironment;
import net.minecraftforge.fml.javafmlmod.FMLJavaModLoadingContext;

@Mod("sealinkmain")
public final class ForgeEntry {
    public ForgeEntry() {
        if (FMLEnvironment.dist == Dist.CLIENT) {
            new MainLink(FMLJavaModLoadingContext.get().getModEventBus());
        }
    }
}
'''
    if mc in ('1.20.6', '1.21.1'):
        entry = entry.replace('ForgeEntry()', 'ForgeEntry(FMLJavaModLoadingContext context)')
        entry = entry.replace('FMLJavaModLoadingContext.get()', 'context')
    (dst/'ForgeEntry.java').write_text(entry, encoding='utf8')

if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('minecraft')
    parser.add_argument('output',type=Path)
    opts=parser.parse_args()
    generate(opts.minecraft,opts.output)

