package local.sealink;

import java.io.IOException;
import java.nio.file.Files;
import java.nio.file.LinkOption;
import java.nio.file.Path;
import java.nio.file.StandardOpenOption;
import java.util.UUID;
import java.util.regex.Pattern;

/** Per-instance binding. Control is granted in memory only, for one world session. */
final class LocalAccess {
    private static final Pattern EDGE_SPACES = Pattern.compile("\\A\\p{Zs}+|\\p{Zs}+\\z");
    private static final Pattern UNSAFE = Pattern.compile("[\\p{Cc}\\p{Cf}\\p{Cs}\\p{Zl}\\p{Zp}]");
    private final Path nameFile;
    private final Path idFile;
    private String owner;
    private UUID profile;
    private boolean control;
    private String session;

    LocalAccess(Path home) {
        nameFile = home.resolve("owner.txt");
        idFile = home.resolve("owner.uuid");
        reset();
    }

    void reset() {
        control = false;
        session = UUID.randomUUID().toString();
    }

    // A saved 1.1 binding can be reused without rewriting it. Never trust a name alone.
    void load() throws IOException {
        reset();
        owner = null;
        profile = null;
        if (Files.notExists(nameFile, LinkOption.NOFOLLOW_LINKS)
                && Files.notExists(idFile, LinkOption.NOFOLLOW_LINKS)) return;
        String name = validName(read(nameFile));
        String uuid = read(idFile);
        try {
            UUID id = UUID.fromString(uuid);
            if (!id.toString().equalsIgnoreCase(uuid)) throw new IOException("Invalid UUID format");
            profile = id;
            owner = name;
        } catch (IllegalArgumentException e) {
            throw new IOException("Invalid profile UUID", e);
        }
    }

    private static String read(Path file) throws IOException {
        if (!Files.isRegularFile(file, LinkOption.NOFOLLOW_LINKS) || Files.size(file) > 512)
            throw new IOException("Invalid binding file");
        String line = Files.readString(file).replaceFirst("^\\uFEFF", "")
                .replaceFirst("(?:\\r\\n|[\\r\\n])\\z", "");
        return EDGE_SPACES.matcher(line).replaceAll("");
    }

    private static String validName(String raw) throws IOException {
        if (raw == null) throw new IOException("Missing profile name");
        String name = EDGE_SPACES.matcher(raw).replaceAll("");
        if (name.isEmpty() || name.codePointCount(0, name.length()) > 64 || UNSAFE.matcher(name).find())
            throw new IOException("Invalid profile name");
        return name;
    }

    void bind(String name, UUID id) throws IOException {
        if (bound() || id == null) throw new IOException("Already bound or missing UUID");
        String checked = validName(name);
        Files.createDirectories(nameFile.getParent());
        Files.writeString(idFile, id.toString(), StandardOpenOption.CREATE_NEW);
        try {
            Files.writeString(nameFile, checked, StandardOpenOption.CREATE_NEW);
        } catch (IOException e) {
            Files.deleteIfExists(idFile);
            throw e;
        }
        load();
    }

    boolean bound() { return owner != null && profile != null; }
    boolean matches(String name, UUID id) {
        return bound() && profile.equals(id) && name != null
                && (owner.equalsIgnoreCase(name) || owner.equalsIgnoreCase(EDGE_SPACES.matcher(name).replaceAll("")));
    }

    String session() { return session; }
    boolean enabled() { return control; }

    boolean toggle(String name, UUID id, boolean paused) {
        boolean allow = !control && !paused && matches(name, id);
        reset();
        control = allow;
        return control;
    }

    boolean accepts(String token, long timestamp, long now) {
        return session.equals(token) && Math.abs((double) now - timestamp) < 3000;
    }
}
