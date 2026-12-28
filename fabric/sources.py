"""Select Fabric hooks and adapt Mojang API changes before javac and Loom remapping."""
from pathlib import Path
import argparse

ROOT = Path(__file__).resolve().parent


def generate(version, output):
    mc = tuple(map(int, version.split(".")))
    if len(mc) == 2:
        mc += (0,)
    source = ROOT / "src"
    files = {}

    def include(folder):
        folder = folder / "java" / "local" / "sealink"
        for file in folder.rglob("*.java"):
            files[file.relative_to(folder).as_posix()] = file.read_text(encoding="utf-8")

    include(source / "main")
    include(source / ("legacy" if mc < (1, 19, 3) else "modern"))
    include(source / ("pose" if mc < (1, 20, 0) else "partial" if mc < (1, 21, 0) else "tracker"))
    shared = ROOT.parent / "src/main/java/local/sealink"
    for name in ("LocalAccess.java", "Protocol.java"):
        files[name] = (shared / name).read_text(encoding="utf-8")

    def replace(old, new, name="FabricLink.java"):
        if old not in files[name]:
            raise ValueError(f"Missing source fragment in {name}: {old}")
        files[name] = files[name].replace(old, new)

    if mc == (1, 19, 0):
        replace("minecraft.player.commandSigned(command, null);",
                "minecraft.player.command(command);", "GameVersion.java")

    if mc >= (1, 21, 2):
        include(source / "keyrecord")
        # Key records arrived two releases before KeyboardInput.tick lost its arguments.
        if mc in ((1, 21, 2), (1, 21, 3)):
            replace('"tick()V", "method_3129()V"', '"tick(ZF)V", "method_3129(ZF)V"',
                    "mixin/MovementMixin.java")
        replace("GameVersion.BLOCK.get(key)", "GameVersion.BLOCK.getValue(key)")
        replace("import net.minecraft.client.player.Input;", "import net.minecraft.client.player.ClientInput;")
        link = files["FabricLink.java"]
        start = link.index("    public void input(")
        end = link.index("    private static int integer(", start)
        files["FabricLink.java"] = link[:start] + """    public String movement(ClientInput in) {
        if (ticksLeft <= 0) return null;
        Minecraft m = Minecraft.getInstance();
        if (!access.enabled() || !ready(m) || m.player.input != in || m.player.isSpectator()
                || m.player.isUsingItem() || System.currentTimeMillis() > expires || blocked()
                || !in.keyPresses.equals(net.minecraft.world.entity.player.Input.EMPTY)
                || in.getMoveVector().x != 0 || in.getMoveVector().y != 0) {
            stop();
            return null;
        }
        ticksLeft--;
        return move;
    }

""" + link[end:]
        if mc < (1, 21, 5):
            replace("moveVector = new Vec2(x, y);", "leftImpulse = x;\n        forwardImpulse = y;",
                    "mixin/MovementMixin.java")

    if mc >= (1, 21, 5):
        replace("p.getInventory().selected + 1", "p.getInventory().getSelectedSlot() + 1")
        replace("p.getInventory().selected = n - 1;", "p.getInventory().setSelectedSlot(n - 1);")

    if mc >= (1, 21, 9):
        include(source / "keyevent")
        replace("p.getName(), p.getId()", "p.name(), p.id()")
        replace("p.getGameProfile().getName()", "p.getGameProfile().name()")
        replace("m.getWindow().getWindow()", "m.getWindow().handle()")
        replace("Minecraft.ON_OSX", 'System.getProperty("os.name", "").startsWith("Mac")')

    if mc >= (1, 21, 11):
        replace("ResourceLocation", "Identifier")
        replace("dimension().location()", "dimension().identifier()")
        replace("p.hasPermissions(2)",
                "p.permissions().hasPermission(net.minecraft.server.permissions.Permissions.COMMANDS_GAMEMASTER)")

    for name, text in files.items():
        dest = output / "local" / "sealink" / name
        dest.parent.mkdir(exist_ok=True, parents=True)
        dest.write_text(text, encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("minecraft")
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    generate(args.minecraft, args.output)
