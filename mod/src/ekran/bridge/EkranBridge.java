package ekran.bridge;

import com.sun.net.httpserver.HttpExchange;
import com.sun.net.httpserver.HttpServer;
import net.minecraftforge.fml.common.Mod;
import net.minecraftforge.fml.common.event.FMLInitializationEvent;

import java.io.IOException;
import java.lang.reflect.Method;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.Executors;

/**
 * Client-side only helper for the Ekran USB screen: serves BetterQuesting progress as JSON on http://127.0.0.1:8765/quests?uuid=...
 * It reads BetterQuesting through reflection only, so it needs no Minecraft or BetterQuesting classes at compile time and works with any
 * 1.12.2 pack that has BetterQuesting 3.x. It never writes anything and only listens on the loopback address.
 */
@Mod(modid = "ekranbridge", name = "Ekran Bridge", version = "1.0.0", clientSideOnly = true,
        acceptedMinecraftVersions = "[1.12.2]", dependencies = "after:betterquesting")
public class EkranBridge {
    static final int PORT = 8765;

    @Mod.EventHandler
    public void init(FMLInitializationEvent e) {
        try { start(); } catch (Throwable t) { log("could not start: " + t); }
    }

    static void start() throws IOException {
        HttpServer s = HttpServer.create(new InetSocketAddress(InetAddress.getLoopbackAddress(), PORT), 0);
        s.createContext("/ping", x -> send(x, "{\"ok\":true,\"mod\":\"ekranbridge\"}"));
        s.createContext("/quests", x -> send(x, questsJson(param(x.getRequestURI().getQuery(), "uuid"))));
        s.setExecutor(Executors.newSingleThreadExecutor(r -> { Thread t = new Thread(r, "ekran-bridge"); t.setDaemon(true); return t; }));
        s.start();
        log("listening on 127.0.0.1:" + PORT);
    }

    static void log(String m) { System.out.println("[EkranBridge] " + m); }

    static String param(String query, String name) {
        if (query == null) return null;
        for (String kv : query.split("&")) { int i = kv.indexOf('='); if (i > 0 && kv.substring(0, i).equals(name)) return kv.substring(i + 1); }
        return null;
    }

    static void send(HttpExchange x, String body) throws IOException {
        byte[] b = body.getBytes(StandardCharsets.UTF_8);
        x.getResponseHeaders().set("Content-Type", "application/json; charset=utf-8");
        x.sendResponseHeaders(200, b.length);
        x.getResponseBody().write(b);
        x.close();
    }

    // The local player's id through Forge's runtime (SRG) names; Ekran normally passes ?uuid= instead, so this is only a fallback.
    static UUID localPlayer() throws Exception {
        Class<?> mc = Class.forName("net.minecraft.client.Minecraft");
        Object game = mc.getMethod("func_71410_x").invoke(null);          // Minecraft.getMinecraft()
        Object player = mc.getField("field_71439_g").get(game);           // .player
        return player == null ? null : (UUID) Class.forName("net.minecraft.entity.Entity").getMethod("func_110124_au").invoke(player);   // getUniqueID()
    }

    static String esc(String s) {
        StringBuilder b = new StringBuilder();
        for (char c : s.replaceAll("§.", "").toCharArray()) {   // drop Minecraft colour codes
            if (c == '"' || c == '\\') b.append('\\').append(c);
            else if (c < 32) b.append(' ');
            else b.append(c);
        }
        return b.toString();
    }

    /** One JSON document: overall counts, then per chapter (quest line) counts and the first three quests that can be done now. */
    static String questsJson(String uuidText) {
        try {
            UUID id = uuidText != null && !uuidText.isEmpty() ? UUID.fromString(uuidText) : localPlayer();
            if (id == null) return "{\"ok\":false,\"error\":\"no player (not in a world)\"}";

            Class<?> ref = Class.forName("betterquesting.api.api.ApiReference"), api = Class.forName("betterquesting.api.api.QuestingAPI");
            Method getApi = api.getMethod("getAPI", Class.forName("betterquesting.api.api.ApiKey"));
            Object qdb = getApi.invoke(null, ref.getField("QUEST_DB").get(null)), ldb = getApi.invoke(null, ref.getField("LINE_DB").get(null));
            if (qdb == null || ldb == null) return "{\"ok\":false,\"error\":\"BetterQuesting database not loaded\"}";

            Class<?> db = Class.forName("betterquesting.api2.storage.IDatabase"), entry = Class.forName("betterquesting.api2.storage.DBEntry");
            Method entries = db.getMethod("getEntries"), entryId = entry.getMethod("getID"), entryValue = entry.getMethod("getValue");
            Method state = Class.forName("betterquesting.api.questing.IQuest").getMethod("getState", UUID.class);
            Method prop = Class.forName("betterquesting.api.properties.IPropertyContainer").getMethod("getProperty", Class.forName("betterquesting.api.properties.IPropertyType"));
            Object nameKey = Class.forName("betterquesting.api.properties.NativeProps").getField("NAME").get(null);
            Method sorted = Class.forName("betterquesting.api.questing.IQuestLineDatabase").getMethod("getSortedEntries");

            Map<Integer, String> st = new HashMap<>(), names = new HashMap<>();
            int total = 0, done = 0, unclaimed = 0, available = 0;
            for (Object e : (List<?>) entries.invoke(qdb)) {
                Object q = entryValue.invoke(e); if (q == null) continue;
                int qid = (Integer) entryId.invoke(e);
                String s = String.valueOf(state.invoke(q, id)); st.put(qid, s);
                Object nm = prop.invoke(q, nameKey); names.put(qid, nm == null ? "Quest " + qid : nm.toString());
                total++;
                if (s.equals("COMPLETED")) done++; else if (s.equals("UNCLAIMED")) { done++; unclaimed++; } else if (s.equals("UNLOCKED")) available++;
            }

            StringBuilder out = new StringBuilder("{\"ok\":true,\"total\":" + total + ",\"done\":" + done + ",\"unclaimed\":" + unclaimed + ",\"available\":" + available + ",\"lines\":[");
            boolean firstLine = true;
            for (Object le : (List<?>) sorted.invoke(ldb)) {
                Object line = entryValue.invoke(le); if (line == null) continue;
                Object ln = prop.invoke(line, nameKey);
                int lt = 0, ld = 0, la = 0; List<String> next = new ArrayList<>();
                for (Object qe : (List<?>) entries.invoke(line)) {
                    int qid = (Integer) entryId.invoke(qe);
                    String s = st.get(qid); if (s == null) continue;
                    lt++;
                    if (s.equals("COMPLETED") || s.equals("UNCLAIMED")) ld++;
                    else if (s.equals("UNLOCKED")) { la++; if (next.size() < 3) next.add(names.get(qid)); }
                }
                if (!firstLine) out.append(',');
                firstLine = false;
                out.append("{\"name\":\"").append(esc(ln == null ? "Chapter" : ln.toString())).append("\",\"total\":").append(lt).append(",\"done\":").append(ld).append(",\"available\":").append(la).append(",\"next\":[");
                for (int i = 0; i < next.size(); i++) out.append(i > 0 ? "," : "").append('"').append(esc(next.get(i))).append('"');
                out.append("]}");
            }
            return out.append("]}").toString();
        } catch (Throwable t) {
            Throwable c = t.getCause() != null ? t.getCause() : t;
            return "{\"ok\":false,\"error\":\"" + esc(c.getClass().getSimpleName() + ": " + c.getMessage()) + "\"}";
        }
    }
}
