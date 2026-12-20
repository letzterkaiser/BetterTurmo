package betterquesting.api2.storage; import java.util.List; public interface IDatabase<T> { int size(); T getValue(int id); List<DBEntry<T>> getEntries(); }
