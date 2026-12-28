"""Generate version-specific NeoForge sources and optionally compile them against a local Mojmap classpath."""
import argparse
import json
import os
import subprocess
import tempfile
import zipfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
MAIN = HERE.parent / 'src/main'
VERSIONS = {
    '1.20.4': '20.4.253', '1.20.6': '20.6.144', '1.21': '21.0.167',
    '1.21.3': '21.3.100', '1.21.4': '21.4.161', '1.21.5': '21.5.101',
    '1.21.8': '21.8.57', '1.21.10': '21.10.64', '1.21.11': '21.11.48'
}
VECTOR = {'1.21.5', '1.21.8', '1.21.10', '1.21.11'}
CATEGORIES = {'1.21.10', '1.21.11'}


def adapt(mc, source):
    """Keep the protocol, file I/O, consent rules and all ten operations in shared code."""
    def sub(old, new):
        nonlocal source
        if old not in source:
            raise ValueError('Missing adapter anchor: ' + old)
        source = source.replace(old, new)

    sub('import net.neoforged.neoforge.client.settings.KeyModifier;',
        'import net.neoforged.neoforge.client.settings.KeyModifier;\n'
        'import net.neoforged.neoforge.client.extensions.IKeyMappingExtension;')
    # Use the NeoForge extension interface, also available when compiling with unpatched Mojmap.
    sub('''        return new KeyMapping("key.sealinkmain." + name, KeyConflictContext.IN_GAME,
                KeyModifier.CONTROL, InputConstants.Type.KEYSYM, code, "key.categories.sealinkmain");''',
        '''        KeyMapping mapping = new KeyMapping("key.sealinkmain." + name, InputConstants.Type.KEYSYM,
                code, "key.categories.sealinkmain") {
            public KeyModifier getDefaultKeyModifier() { return KeyModifier.CONTROL; }
        };
        var extension = (IKeyMappingExtension) mapping;
        extension.setKeyConflictContext(KeyConflictContext.IN_GAME);
        extension.setKeyModifierAndCode(KeyModifier.CONTROL, mapping.getDefaultKey());
        return mapping;''')
    sub('mapping.isActiveAndMatches(key)', '((IKeyMappingExtension) mapping).isActiveAndMatches(key)')
    sub('mapping.getKeyModifier()', '((IKeyMappingExtension) mapping).getKeyModifier()')
    if mc.startswith('1.20.'):
        sub('ResourceLocation.parse(', 'new ResourceLocation(')
    if mc == '1.20.4':
        sub('''            var mods = net.neoforged.fml.ModList.get();
            minecraftVersion = mods.getModContainerById("minecraft").map(c -> c.getModInfo().getVersion().toString()).orElse("unknown");
            loaderVersion = mods.getModContainerById("neoforge").map(c -> c.getModInfo().getVersion().toString()).orElse("unknown");''',
            '''            var versions = net.neoforged.fml.loading.FMLLoader.versionInfo();
            minecraftVersion = versions.mcVersion();
            loaderVersion = versions.neoForgeVersion();''')
        sub('import net.neoforged.neoforge.client.event.ClientTickEvent;',
            'import net.neoforged.neoforge.event.TickEvent;')
        sub('ClientTickEvent.Post', 'TickEvent.ClientTickEvent')
        sub('private void poll(TickEvent.ClientTickEvent event) {',
            'private void poll(TickEvent.ClientTickEvent event) {\n        if (event.phase != TickEvent.Phase.END) return;')
        sub('@Mod(value = "sealinkmain", dist = Dist.CLIENT)', '@Mod("sealinkmain")')
        sub('public MainLink(IEventBus modBus) {', 'public MainLink(IEventBus modBus) {\n'
            '        if (net.neoforged.fml.loading.FMLEnvironment.dist != Dist.CLIENT) return;')
    if mc in VECTOR or mc in {'1.21.3', '1.21.4'}:
        sub('BuiltInRegistries.BLOCK.get(key)', 'BuiltInRegistries.BLOCK.getValue(key)')
        sub('''                || in.jumping || in.shiftKeyDown || in.up || in.down || in.left || in.right
                || in.forwardImpulse != 0 || in.leftImpulse != 0) {''',
            '''                || !in.keyPresses.equals(net.minecraft.world.entity.player.Input.EMPTY)
                || in.getMoveVector().lengthSquared() != 0) {''')
        start = source.index('        switch (move) {')
        end = source.index('        ticksLeft--;', start)
        vector = ('        in.moveVector = new net.minecraft.world.phys.Vec2(x, z);\n' if mc in VECTOR
                  else '        in.leftImpulse = x;\n        in.forwardImpulse = z;\n')
        source = source[:start] + '''        int x = move.equals("left") ? 1 : move.equals("right") ? -1 : 0;
        int z = move.equals("forward") ? 1 : move.equals("back") ? -1 : 0;
        in.keyPresses = new net.minecraft.world.entity.player.Input(z > 0, z < 0, x > 0, x < 0,
                move.equals("jump"), false, false);
''' + vector + source[end:]
    if mc in VECTOR:
        sub('p.getInventory().selected = n - 1;', 'p.getInventory().setSelectedSlot(n - 1);')
        sub('p.getInventory().selected + 1', 'p.getInventory().getSelectedSlot() + 1')
    if mc in CATEGORIES:
        sub('p.getName()', 'p.name()')
        sub('p.getId()', 'p.id()')
        sub('getGameProfile().getName()', 'getGameProfile().name()')
        sub('InputConstants.getKey(event.getKey(), event.getScanCode())', 'InputConstants.getKey(event.getKeyEvent())')
        sub('private static KeyMapping shortcut', '''private static final KeyMapping.Category CATEGORY =
            new KeyMapping.Category(ResourceLocation.parse("sealinkmain:main"));

    private static KeyMapping shortcut''')
        sub('code, "key.categories.sealinkmain"', 'code, CATEGORY')
        sub('event.register(bindKey =', 'event.registerCategory(CATEGORY);\n        event.register(bindKey =')
        sub('Minecraft.ON_OSX ? GLFW.GLFW_MOD_SUPER : GLFW.GLFW_MOD_CONTROL',
            'net.minecraft.client.input.InputQuirks.EDIT_SHORTCUT_KEY_MODIFIER')
    if mc == '1.21.11':
        sub('ResourceLocation', 'Identifier')
        sub('m.level.dimension().location()', 'm.level.dimension().identifier()')
        sub('p.hasPermissions(2)', 'p.permissions().hasPermission(net.minecraft.server.permissions.Permissions.COMMANDS_GAMEMASTER)')
        sub('KeyModifier.CONTROL', 'KeyModifier.CONTROL_OR_COMMAND')
        sub('case CONTROL -> net.minecraft.client.input.InputQuirks.EDIT_SHORTCUT_KEY_MODIFIER;',
            'case CONTROL -> GLFW.GLFW_MOD_CONTROL;\n'
            '            case CONTROL_OR_COMMAND -> net.minecraft.client.input.InputQuirks.EDIT_SHORTCUT_KEY_MODIFIER;')
    return source


def generate(mc, target):
    java = target / 'java/local/sealink'
    resources = target / 'resources'
    meta = resources / 'META-INF'
    languages = resources / 'assets/sealinkmain/lang'
    for directory in [java, meta, languages]:
        directory.mkdir(parents=True, exist_ok=True)
    for name in ('MainLink.java', 'LocalAccess.java', 'Protocol.java'):
        source = (MAIN / 'java/local/sealink' / name).read_text(encoding='utf8')
        if name == 'MainLink.java':
            source = adapt(mc, source)
        (java / name).write_text(source, encoding='utf8', newline='\n')
    for name in ('en_us.json', 'zh_cn.json'):
        text = (MAIN / 'resources/assets/sealinkmain/lang' / name).read_text(encoding='utf8')
        if mc in CATEGORIES:
            text = text.replace('"key.categories.sealinkmain"', '"key.category.sealinkmain.main"')
        json.loads(text)
        (languages / name).write_text(text, encoding='utf8', newline='\n')
    if mc in VECTOR:
        (meta / 'accesstransformer.cfg').write_bytes(b'public net.minecraft.client.player.ClientInput moveVector\n')
    config = (MAIN / 'resources/META-INF/neoforge.mods.toml').read_text(encoding='utf8')
    neo = VERSIONS[mc]
    major, minor, _ = neo.split('.')
    config = config.replace('[1.21.1]', f'[{mc}]').replace('[21.1.256,21.2)', f'[{neo},{major}.{int(minor)+1})')
    config = config.replace('loaderVersion="[4,)"', 'loaderVersion="[1,)"' if mc == '1.20.4' else 'loaderVersion="[3,)"')
    filename = 'mods.toml' if mc == '1.20.4' else 'neoforge.mods.toml'
    (meta / filename).write_text(config, encoding='utf8', newline='\n')


def build(mc, output, classpath, jdk):
    output.mkdir(parents=True, exist_ok=True)
    src = output / mc / 'src/main'
    generate(mc, src)
    if not classpath:
        return src
    cp = classpath.read_text(encoding='utf-8-sig').strip().replace('\n', os.pathsep)
    javac = str(jdk / 'bin/javac') if jdk else 'javac'
    java = str(jdk / 'bin/java') if jdk else 'java'
    with tempfile.TemporaryDirectory(dir=output / mc) as work:
        tmp = Path(work)
        classes = tmp / 'classes'
        if mc in VECTOR:
            prepared = tmp / 'compiler-only'
            subprocess.run([java, '-cp', cp, str(HERE / 'PrepareInput.java'), str(prepared)], check=True)
            cp = str(prepared) + os.pathsep + cp
        release = '17' if mc == '1.20.4' else '21'
        files = sorted((src / 'java/local/sealink').glob('*.java'))
        subprocess.run([javac, '--release', release, '-proc:none', '-encoding', 'UTF-8',
                        '-d', str(classes), '-classpath', cp, *map(str, files)], check=True)
        entries = {'META-INF/MANIFEST.MF': b'Manifest-Version: 1.0\r\n\r\n'}
        for base, pattern in [(classes, 'local/sealink/*.class'), (src / 'resources', '**/*')]:
            for file in sorted(base.glob(pattern)):
                if file.is_file():
                    entries[file.relative_to(base).as_posix()] = file.read_bytes()
        jar = output / f'sealink-main-1.2.1-neoforge-{mc}.jar'
        with zipfile.ZipFile(jar, 'w') as z:
            for name, data in entries.items():
                z.writestr(zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0)), data,
                           compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)
        return jar


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('minecraft', choices=VERSIONS)
    parser.add_argument('output', type=Path)
    parser.add_argument('--classpath-file', type=Path, help='Local classpath file. Without this flag, generate sources only.')
    parser.add_argument('--jdk', type=Path, help='JDK 21 home directory')
    args = parser.parse_args()
    print(build(args.minecraft, args.output.resolve(), args.classpath_file, args.jdk))
