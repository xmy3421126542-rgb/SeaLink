package local.sealink;

import static local.sealink.Protocol.check;

import com.google.gson.Gson;
import com.google.gson.JsonArray;
import com.google.gson.JsonObject;
import com.google.gson.JsonParser;
import com.mojang.blaze3d.platform.InputConstants;
import java.io.IOException;
import java.nio.charset.CharacterCodingException;
import java.nio.file.AtomicMoveNotSupportedException;
import java.nio.file.Files;
import java.nio.file.LinkOption;
import java.nio.file.Path;
import java.nio.file.StandardCopyOption;
import net.minecraft.client.KeyMapping;
import net.minecraft.client.Minecraft;
import net.minecraft.core.BlockPos;
import net.minecraft.core.registries.BuiltInRegistries;
import net.minecraft.network.chat.Component;
import net.minecraft.resources.ResourceLocation;
import net.minecraft.world.InteractionHand;
import net.minecraft.world.item.BlockItem;
import net.minecraft.world.item.ItemStack;
import net.minecraft.world.phys.BlockHitResult;
import net.minecraft.world.phys.HitResult;
import net.neoforged.api.distmarker.Dist;
import net.neoforged.bus.api.IEventBus;
import net.neoforged.fml.common.Mod;
import net.neoforged.fml.loading.FMLPaths;
import net.neoforged.neoforge.client.event.ClientTickEvent;
import net.neoforged.neoforge.client.event.InputEvent;
import net.neoforged.neoforge.client.event.MovementInputUpdateEvent;
import net.neoforged.neoforge.client.event.RegisterKeyMappingsEvent;
import net.neoforged.neoforge.client.event.RenderGuiEvent;
import net.neoforged.neoforge.client.settings.KeyConflictContext;
import net.neoforged.neoforge.client.settings.KeyModifier;
import net.neoforged.neoforge.common.NeoForge;
import org.lwjgl.glfw.GLFW;

@Mod(value = "sealinkmain", dist = Dist.CLIENT)
public final class MainLink {
    private static final Path HOME = FMLPaths.GAMEDIR.get().toAbsolutePath().normalize().resolve("SeaLink");
    private static final Path DIR = HOME.resolve("link");
    private static final Path IN = DIR.resolve("request.json");
    private static final Path STOP = DIR.resolve("PAUSED");
    private static final Path REVOKE = DIR.resolve("REVOKE");
    private static final Gson JSON = new Gson();
    private final LocalAccess access = new LocalAccess(HOME);
    private KeyMapping bindKey, controlKey;
    private Object connection, level, player;
    private boolean initialized, inWorld, profileError, paused, errorLogged;
    private boolean dirty = true;
    private long tick, expires;
    private int ticksLeft;
    private String move = "";
    private String minecraftVersion, loaderVersion;

    public MainLink(IEventBus modBus) {
        modBus.addListener(RegisterKeyMappingsEvent.class, this::registerKeys);
        NeoForge.EVENT_BUS.addListener(InputEvent.Key.class, this::onKey);
        NeoForge.EVENT_BUS.addListener(InputEvent.MouseButton.Post.class, this::onMouse);
        NeoForge.EVENT_BUS.addListener(ClientTickEvent.Post.class, this::poll);
        NeoForge.EVENT_BUS.addListener(MovementInputUpdateEvent.class, this::input);
        NeoForge.EVENT_BUS.addListener(RenderGuiEvent.Post.class, this::hud);
    }

    private static KeyMapping shortcut(String name, int code) {
        return new KeyMapping("key.sealinkmain." + name, KeyConflictContext.IN_GAME,
                KeyModifier.CONTROL, InputConstants.Type.KEYSYM, code, "key.categories.sealinkmain");
    }

    private void registerKeys(RegisterKeyMappingsEvent event) {
        event.register(bindKey = shortcut("bind", GLFW.GLFW_KEY_F8));
        event.register(controlKey = shortcut("control", GLFW.GLFW_KEY_F9));
    }

    // Act on a fresh press, never on a held key's repeated clicks or a queued menu click.
    private void onKey(InputEvent.Key event) {
        if (event.getAction() == GLFW.GLFW_PRESS)
            pressed(InputConstants.getKey(event.getKey(), event.getScanCode()), event.getModifiers());
    }

    private void onMouse(InputEvent.MouseButton.Post event) {
        if (event.getAction() == GLFW.GLFW_PRESS)
            pressed(InputConstants.Type.MOUSE.getOrCreate(event.getButton()), event.getModifiers());
    }

    private static boolean matches(KeyMapping mapping, InputConstants.Key key, int modifiers) {
        if (!mapping.isActiveAndMatches(key)) return false;
        int mask = GLFW.GLFW_MOD_CONTROL | GLFW.GLFW_MOD_SHIFT | GLFW.GLFW_MOD_ALT | GLFW.GLFW_MOD_SUPER;
        int expected = switch (mapping.getKeyModifier()) {
            case CONTROL -> Minecraft.ON_OSX ? GLFW.GLFW_MOD_SUPER : GLFW.GLFW_MOD_CONTROL;
            case SHIFT -> GLFW.GLFW_MOD_SHIFT;
            case ALT -> GLFW.GLFW_MOD_ALT;
            case NONE -> 0;
        };
        return (modifiers & mask) == expected;
    }

    private static boolean present(Minecraft m) {
        return m.player != null && m.level != null && m.gameMode != null && m.getConnection() != null;
    }

    private boolean current(Minecraft m) {
        return initialized && inWorld && present(m) && connection == m.getConnection()
                && level == m.level && player == m.player;
    }

    private boolean linked(Minecraft m) {
        if (!current(m) || profileError || !access.bound()) return false;
        var p = m.player.getGameProfile();
        return access.matches(p.getName(), p.getId());
    }

    private static boolean menu(Minecraft m) {
        return m.screen != null || m.getOverlay() != null || m.isPaused();
    }

    private boolean ready(Minecraft m) {
        // A background game may run normally. Only local key presses require focus.
        return linked(m) && !menu(m) && m.player.isAlive() && !m.player.isPassenger();
    }

    private static boolean marked(Path path) {
        return !Files.notExists(path, LinkOption.NOFOLLOW_LINKS);
    }

    private boolean blocked() {
        return paused || marked(STOP) || marked(REVOKE);
    }

    private static void note(Minecraft m, String key, Object... args) {
        if (m.player != null) m.player.displayClientMessage(Component.literal("[SeaLink] ")
                .append(Component.translatable("sealinkmain." + key, args)), false);
    }

    private void notice(Minecraft m) {
        if (!current(m)) return;
        if (profileError) note(m, "invalid");
        else if (!access.bound()) note(m, "unbound", bindKey.getTranslatedKeyMessage());
        else if (!linked(m)) note(m, "mismatch");
        else if (paused) note(m, "paused");
        else note(m, "readonly", controlKey.getTranslatedKeyMessage());
    }

    private void pressed(InputConstants.Key key, int modifiers) {
        if (bindKey == null || controlKey == null) return;
        boolean bind = matches(bindKey, key, modifiers);
        boolean toggle = matches(controlKey, key, modifiers);
        if (!bind && !toggle) return;
        Minecraft m = Minecraft.getInstance();
        if (!m.isWindowActive() || menu(m) || !current(m)) return;
        try {
            if (toggle && access.enabled()) {
                reset();
                note(m, "disabled");
            } else if (bind && toggle) {
                note(m, "conflict");
            } else if (bind) {
                if (profileError || access.bound()) {
                    if (linked(m)) note(m, "bound");
                    else notice(m);
                    return;
                }
                var p = m.player.getGameProfile();
                access.bind(p.getName(), p.getId());
                dirty = true;
                notice(m);
            } else if (!linked(m)) {
                notice(m);
            } else if (blocked() || !ready(m)) {
                note(m, "blocked");
            } else {
                var p = m.player.getGameProfile();
                boolean enabled = access.toggle(p.getName(), p.getId(), blocked());
                dirty = true;
                if (enabled) note(m, "enabled", controlKey.getTranslatedKeyMessage());
                else note(m, "blocked");
            }
        } catch (Exception e) {
            reset();
            note(m, "failed");
        }
    }

    private void hud(RenderGuiEvent.Post event) {
        if (!access.enabled() || paused) return;
        Minecraft m = Minecraft.getInstance();
        if (!linked(m) || m.options.hideGui) return;
        Component text = Component.translatable("sealinkmain.hud", controlKey.getTranslatedKeyMessage());
        var graphics = event.getGuiGraphics();
        graphics.fill(4, 4, m.font.width(text) + 14, 10 + m.font.lineHeight, 0xD0211B12);
        graphics.fill(4, 4, 6, 10 + m.font.lineHeight, 0xFFFFBA43);
        graphics.drawString(m.font, text, 10, 7, 0xFFFFD989);
    }

    private static String item(ItemStack stack) {
        return BuiltInRegistries.ITEM.getKey(stack.getItem()).toString();
    }

    private static String dim(Minecraft m) {
        return m.level.dimension().location().toString();
    }

    private JsonObject status(Minecraft m) {
        boolean online = linked(m);
        boolean control = online && !paused && access.enabled();
        JsonObject j = new JsonObject();
        j.addProperty("version", "1.2.1");
        if (minecraftVersion == null) {
            var mods = net.neoforged.fml.ModList.get();
            minecraftVersion = mods.getModContainerById("minecraft").map(c -> c.getModInfo().getVersion().toString()).orElse("unknown");
            loaderVersion = mods.getModContainerById("neoforge").map(c -> c.getModInfo().getVersion().toString()).orElse("unknown");
        }
        j.addProperty("minecraft", minecraftVersion);
        j.addProperty("loader", "NeoForge");
        j.addProperty("loaderVersion", loaderVersion);
        j.addProperty("protocol", Protocol.VERSION);
        j.addProperty("time", System.currentTimeMillis());
        j.addProperty("online", online);
        j.addProperty("multiplayer", online && !m.isLocalServer());
        j.addProperty("paused", paused);
        j.addProperty("control", control);
        j.addProperty("binding", profileError ? "invalid" : !access.bound() ? "unbound"
                : !current(m) ? "offline" : online ? "matched" : "mismatch");
        if (online) {
            var p = m.player;
            j.addProperty("session", access.session());
            j.addProperty("name", p.getGameProfile().getName());
            j.addProperty("dimension", dim(m));
            j.addProperty("mode", m.gameMode.getPlayerMode().getName());
            j.addProperty("ready", control && ready(m));
            j.addProperty("menu", menu(m));
            j.addProperty("x", p.getX());
            j.addProperty("y", p.getY());
            j.addProperty("z", p.getZ());
            j.addProperty("yaw", p.getYRot());
            j.addProperty("pitch", p.getXRot());
            j.addProperty("health", p.getHealth());
            j.addProperty("flying", p.getAbilities().flying);
            j.addProperty("slot", p.getInventory().selected + 1);
            j.addProperty("hand", item(p.getMainHandItem()));
            if (m.hitResult instanceof BlockHitResult hit && hit.getType() == HitResult.Type.BLOCK)
                j.addProperty("crosshair", hit.getBlockPos().toShortString() + " " + hit.getDirection().getName());
        }
        return j;
    }

    private void stop() {
        ticksLeft = 0;
        expires = 0;
        move = "";
    }

    private void reset() {
        stop();
        access.reset();
        dirty = true;
    }

    private void input(MovementInputUpdateEvent event) {
        if (ticksLeft <= 0) return;
        Minecraft m = Minecraft.getInstance();
        var in = event.getInput();
        if (!access.enabled() || !ready(m) || m.player != event.getEntity() || m.player.isSpectator()
                || m.player.isUsingItem() || System.currentTimeMillis() > expires || blocked()
                || in.jumping || in.shiftKeyDown || in.up || in.down || in.left || in.right
                || in.forwardImpulse != 0 || in.leftImpulse != 0) {
            stop();
            return;
        }
        switch (move) {
            case "forward" -> { in.up = true; in.forwardImpulse = 1; }
            case "back" -> { in.down = true; in.forwardImpulse = -1; }
            case "left" -> { in.left = true; in.leftImpulse = 1; }
            case "right" -> { in.right = true; in.leftImpulse = -1; }
            case "jump" -> in.jumping = true;
        }
        ticksLeft--;
    }

    private static int integer(JsonArray a, int index) {
        return Integer.parseInt(a.get(index).getAsString());
    }

    private static BlockPos point(Minecraft m, JsonArray a) {
        var b = new BlockPos(integer(a, 0), integer(a, 1), integer(a, 2));
        check(m.level.isInWorldBounds(b) && m.level.hasChunk(b.getX() >> 4, b.getZ() >> 4), "unloaded");
        return b;
    }

    private static void find(Minecraft m, JsonArray a, JsonObject out) {
        var key = ResourceLocation.parse(a.get(0).getAsString());
        check(BuiltInRegistries.BLOCK.containsKey(key), "unknown block");
        var wanted = BuiltInRegistries.BLOCK.get(key);
        int r = Protocol.radius(integer(a, 1));
        int limit = a.size() == 3 ? Protocol.maxResults(integer(a, 2)) : Protocol.MAX_RESULTS;
        var center = m.player.blockPosition();
        var hits = new JsonArray();
        boolean complete = true;
        for (var b : BlockPos.betweenClosed(center.offset(-r, -r, -r), center.offset(r, r, r))) {
            if (!m.level.isInWorldBounds(b)) continue;
            if (!m.level.hasChunk(b.getX() >> 4, b.getZ() >> 4)) {
                complete = false;
                continue;
            }
            if (m.level.getBlockState(b).is(wanted)) {
                if (hits.size() == limit) {
                    complete = false;
                    break;
                }
                hits.add(b.toShortString());
            }
        }
        out.add("matches", hits);
        out.addProperty("complete", complete);
    }

    private void handle(Minecraft m, String op, JsonArray a, JsonObject out) {
        Protocol.checkRequest(op, a.size(), blocked(), access.enabled());
        var p = m.player;
        switch (op) {
            case "stop" -> { stop(); return; }
            case "ping" -> {
                JsonObject client = status(m);
                client.remove("session");
                out.add("client", client);
                return;
            }
            case "read" -> {
                out.addProperty("state", m.level.getBlockState(point(m, a)).toString());
                return;
            }
            case "find" -> { find(m, a, out); return; }
            case "hotbar" -> {
                JsonArray slots = new JsonArray();
                for (int i = 0; i < 9; i++) {
                    var s = p.getInventory().getItem(i);
                    slots.add(item(s) + " " + s.getCount());
                }
                out.add("slots", slots);
                return;
            }
        }
        check(ready(m) && !blocked(), "paused or menu");
        check(ticksLeft == 0, "moving");
        switch (op) {
            case "look" -> {
                float yaw = Protocol.angle(a.get(0).getAsString(), 360);
                float pitch = Protocol.angle(a.get(1).getAsString(), 90);
                p.setYRot(yaw);
                p.setXRot(pitch);
            }
            case "slot" -> {
                int n = integer(a, 0);
                check(n >= 1 && n <= 9, "slot 1..9");
                p.getInventory().selected = n - 1;
            }
            case "move" -> {
                String direction = a.get(0).getAsString();
                int count = integer(a, 1);
                Protocol.checkMove(direction, count);
                check(!p.isSpectator() && !p.isUsingItem(), "player busy");
                move = direction;
                expires = System.currentTimeMillis() + 1500;
                ticksLeft = count;
            }
            case "place" -> {
                var b = point(m, a);
                check(!p.isSpectator() && !p.isUsingItem() && p.getMainHandItem().getItem() instanceof BlockItem,
                        "hold a block");
                check(m.hitResult instanceof BlockHitResult && m.hitResult.getType() == HitResult.Type.BLOCK,
                        "aim at support");
                var hit = (BlockHitResult) m.hitResult;
                check(hit.getBlockPos().relative(hit.getDirection()).equals(b) && m.level.getBlockState(b).isAir(),
                        "target must be adjacent air");
                var support = m.level.getBlockState(hit.getBlockPos());
                check(!support.canBeReplaced() && !support.hasBlockEntity()
                        && support.isCollisionShapeFullBlock(m.level, hit.getBlockPos()), "use a solid support");
                var result = m.gameMode.useItemOn(p, InteractionHand.MAIN_HAND, hit);
                out.addProperty("interaction", result.toString());
            }
            case "build" -> {
                var b = point(m, a);
                String id = a.get(3).getAsString();
                Protocol.checkBuildId(id);
                var key = ResourceLocation.parse(id);
                check(BuiltInRegistries.BLOCK.containsKey(key), "vanilla block ID");
                var target = BuiltInRegistries.BLOCK.get(key).defaultBlockState();
                check(!target.isAir() && !target.hasBlockEntity() && target.isCollisionShapeFullBlock(m.level, b),
                        "solid block only");
                check(p.isCreative() && p.hasPermissions(2) && m.level.getBlockState(b).isAir(),
                        "creative OP and air required");
                m.getConnection().sendCommand("setblock " + b.getX() + " " + b.getY() + " " + b.getZ() + " " + id + " keep");
                out.addProperty("result", "sent; verify with read");
            }
            default -> throw new IllegalArgumentException("unsupported");
        }
    }

    private static void save(String filename, JsonObject data) throws IOException {
        Path temp = Files.createTempFile(DIR, filename, ".tmp");
        Path destination = DIR.resolve(filename);
        try {
            Files.writeString(temp, JSON.toJson(data));
            try {
                Files.move(temp, destination, StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING);
            } catch (AtomicMoveNotSupportedException e) {
                Files.move(temp, destination, StandardCopyOption.REPLACE_EXISTING);
            }
        } finally {
            Files.deleteIfExists(temp);
        }
    }

    private void receive(Minecraft m) throws IOException {
        if (!Files.isRegularFile(IN, LinkOption.NOFOLLOW_LINKS)) return;
        if (Files.size(IN) > Protocol.MAX_BYTES) {
            Files.delete(IN);
            return;
        }
        String text;
        try {
            text = Files.readString(IN);
        } catch (CharacterCodingException e) {
            Files.deleteIfExists(IN);
            return;
        }
        Files.delete(IN);
        JsonObject out = new JsonObject();
        try {
            var request = JsonParser.parseString(text).getAsJsonObject();
            String id = request.get("id").getAsString();
            if (!id.matches("[a-f0-9]{24}")) return;
            out.addProperty("id", id);
            // Version 1.1 clients omit the protocol number.
            if (request.has("protocol"))
                check(Integer.parseInt(request.get("protocol").getAsString()) == Protocol.VERSION, "unsupported protocol");
            check(linked(m) && dim(m).equals(request.get("dimension").getAsString()), "connection changed");
            check(access.accepts(request.get("session").getAsString(), request.get("time").getAsLong(),
                    System.currentTimeMillis()), "expired or session changed");
            var args = request.has("args") ? request.getAsJsonArray("args") : new JsonArray();
            handle(m, request.get("op").getAsString(), args, out);
            out.addProperty("ok", true);
        } catch (RuntimeException e) {
            if (!out.has("id")) return;
            out.addProperty("ok", false);
            out.addProperty("reason", e.getClass() == IllegalArgumentException.class ? e.getMessage() : "bad request");
        }
        save("reply.json", out);
    }

    private void poll(ClientTickEvent.Post event) {
        Minecraft m = Minecraft.getInstance();
        try {
            boolean changed = !initialized || connection != m.getConnection() || level != m.level
                    || player != m.player || inWorld != present(m);
            if (changed) {
                reset();
                Files.createDirectories(DIR);
                try {
                    access.load();
                    profileError = false;
                } catch (IOException ex) {
                    profileError = true;
                }
                connection = m.getConnection();
                level = m.level;
                player = m.player;
                inWorld = present(m);
                initialized = true;
            }
            if (++tick % 2 != 0 && !dirty) return;
            boolean was = paused;
            boolean revoke = marked(REVOKE);
            boolean invalidMarker = revoke && !Files.isRegularFile(REVOKE, LinkOption.NOFOLLOW_LINKS);
            paused = marked(STOP) || invalidMarker;
            revoke = revoke && !invalidMarker;
            if (was != paused || revoke || (access.enabled() && !linked(m))) reset();
            if (paused || !ready(m)) stop();
            if (dirty || tick % 20 == 0) {
                save("status.json", status(m));
                dirty = false;
            }
            if (revoke) Files.deleteIfExists(REVOKE);
            if (changed || ((was != paused || (revoke && !paused)) && linked(m))) notice(m);
            receive(m);
            errorLogged = false;
        } catch (Exception e) {
            reset();
            if (!errorLogged) {
                System.err.println("[sealinkmain] Local link unavailable: " + e.getClass().getSimpleName());
                note(m, "unavailable");
                errorLogged = true;
            }
        }
    }
}
