import java.nio.file.Files;
import java.nio.file.Path;
import org.objectweb.asm.ClassReader;
import org.objectweb.asm.ClassVisitor;
import org.objectweb.asm.ClassWriter;
import org.objectweb.asm.FieldVisitor;
import org.objectweb.asm.Opcodes;

/**
 * Build-only helper for javac against the unpatched Mojmap client.
 * Mirror the one field visibility change in the mod's access transformer.
 * The temporary class goes on the compiler classpath only, never in the mod.
 */
final class PrepareInput extends ClassVisitor {
    private boolean found;

    PrepareInput(ClassWriter writer) {
        super(Opcodes.ASM9, writer);
    }

    @Override
    public FieldVisitor visitField(int access, String name, String descriptor, String signature, Object value) {
        if (name.equals("moveVector") && descriptor.equals("Lnet/minecraft/world/phys/Vec2;")) {
            if ((access & Opcodes.ACC_FINAL) != 0) throw new IllegalArgumentException("Final movement vector");
            access = (access & ~(Opcodes.ACC_PRIVATE | Opcodes.ACC_PROTECTED)) | Opcodes.ACC_PUBLIC;
            found = true;
        }
        return super.visitField(access, name, descriptor, signature, value);
    }

    public static void main(String[] args) throws Exception {
        String type = "net/minecraft/client/player/ClientInput";
        ClassReader reader = new ClassReader(type);
        ClassWriter writer = new ClassWriter(reader, 0);
        PrepareInput helper = new PrepareInput(writer);
        reader.accept(helper, 0);
        if (!helper.found) throw new IllegalArgumentException("Missing ClientInput.moveVector");
        Path out = Path.of(args[0]).resolve(type + ".class");
        Files.createDirectories(out.getParent());
        Files.write(out, writer.toByteArray());
    }
}
