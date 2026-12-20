package ekran.bridge;

import betterquesting.api.api.*;
import betterquesting.api.enums.EnumQuestState;
import betterquesting.api.properties.*;
import betterquesting.api.questing.*;
import betterquesting.api2.storage.DBEntry;
import java.util.*;

// Runs EkranBridge.questsJson against stand-ins for the BetterQuesting API (same names and signatures as the real jar's javap output).
public class BridgeTest {
    static int fails = 0;
    static void check(boolean ok, String what) { System.out.println((ok ? "ok   " : "FAIL ") + what); if (!ok) fails++; }

    static IQuest quest(String name, EnumQuestState s) {
        return new IQuest() {
            public EnumQuestState getState(UUID id) { return s; }
            @SuppressWarnings("unchecked") public <T> T getProperty(IPropertyType<T> t) { return (T) name; }
        };
    }
    static IQuestLine line(String name, int... ids) {
        List<DBEntry<IQuestLineEntry>> es = new ArrayList<>();
        for (int i : ids) es.add(new DBEntry<IQuestLineEntry>(i, new IQuestLineEntry() { }));
        return new IQuestLine() {
            public int size() { return es.size(); }
            public IQuestLineEntry getValue(int id) { return null; }
            public List<DBEntry<IQuestLineEntry>> getEntries() { return es; }
            @SuppressWarnings("unchecked") public <T> T getProperty(IPropertyType<T> t) { return (T) name; }
        };
    }

    public static void main(String[] a) {
        List<DBEntry<IQuest>> qs = new ArrayList<>();
        qs.add(new DBEntry<>(1, quest("Start \u00a7aHere", EnumQuestState.COMPLETED)));
        qs.add(new DBEntry<>(2, quest("Mine \"iron\"", EnumQuestState.UNCLAIMED)));
        qs.add(new DBEntry<>(3, quest("Smelt it", EnumQuestState.UNLOCKED)));
        qs.add(new DBEntry<>(4, quest("Craft a pick", EnumQuestState.UNLOCKED)));
        qs.add(new DBEntry<>(5, quest("Locked one", EnumQuestState.LOCKED)));
        qs.add(new DBEntry<>(6, quest("Magic 1", EnumQuestState.UNLOCKED)));
        List<DBEntry<IQuestLine>> ls = new ArrayList<>();
        ls.add(new DBEntry<>(0, line("Basics", 1, 2, 3, 4, 5)));
        ls.add(new DBEntry<>(1, line("Magic", 6, 99)));   // 99 does not exist: must be ignored
        QuestingAPI.registerAPI(ApiReference.QUEST_DB, new IQuestDatabase() {
            public int size() { return qs.size(); } public IQuest getValue(int id) { return null; } public List<DBEntry<IQuest>> getEntries() { return qs; } });
        QuestingAPI.registerAPI(ApiReference.LINE_DB, new IQuestLineDatabase() {
            public int size() { return ls.size(); } public IQuestLine getValue(int id) { return null; } public List<DBEntry<IQuestLine>> getEntries() { return ls; }
            public List<DBEntry<IQuestLine>> getSortedEntries() { return ls; } });

        String j = EkranBridge.questsJson("11111111-2222-3333-4444-555555555555");
        System.out.println(j);
        check(j.startsWith("{\"ok\":true,\"total\":6,\"done\":2,\"unclaimed\":1,\"available\":3,"), "overall: 6 quests, 2 done (1 unclaimed), 3 available");
        check(j.contains("{\"name\":\"Basics\",\"total\":5,\"done\":2,\"available\":2,\"next\":[\"Smelt it\",\"Craft a pick\"]}"), "chapter Basics counts and next quests");
        check(j.contains("{\"name\":\"Magic\",\"total\":1,\"done\":0,\"available\":1,\"next\":[\"Magic 1\"]}"), "chapter Magic ignores a quest id that does not exist");
        check(!j.contains("\u00a7") && EkranBridge.questsJson("not-a-uuid").contains("\"ok\":false"), "colour codes removed; a bad uuid gives ok:false, not a crash");
        check(EkranBridge.param("a=1&uuid=xyz", "uuid").equals("xyz") && EkranBridge.param(null, "uuid") == null, "query parameter parsing");
        QuestingAPI.registerAPI(ApiReference.QUEST_DB, null);
        check(EkranBridge.questsJson("11111111-2222-3333-4444-555555555555").contains("database not loaded"), "no database (not in a world) is reported");
        System.exit(fails == 0 ? 0 : 1);
    }
}
