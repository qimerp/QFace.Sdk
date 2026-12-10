using System.Collections.ObjectModel;

namespace QFace.Sdk.Extensions;

public static class CollectionExtensions
{
    public static bool IsNullOrEmpty<T>(this IEnumerable<T>? collection)
    {
        return collection == null || !collection.Any();
    }
    
    public static IEnumerable<T> DefaultIfEmpty<T>(this IEnumerable<T>? collection, IEnumerable<T> defaultValue)
    {
        return collection.IsNullOrEmpty() ? defaultValue : collection;
    }
    
    public static void AddRange<T>(this ICollection<T> collection, IEnumerable<T> items)
    {
        if (collection == null) throw new ArgumentNullException(nameof(collection));
        if (items == null) return;
        
        foreach (var item in items)
        {
            collection.Add(item);
        }
    }
    
    public static ReadOnlyCollection<T> ToReadOnlyCollection<T>(this IEnumerable<T> collection)
    {
        if (collection == null) throw new ArgumentNullException(nameof(collection));
        
        return new ReadOnlyCollection<T>(collection.ToList());
    }
    
    public static IEnumerable<TSource> DistinctBy<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> keySelector)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (keySelector == null) throw new ArgumentNullException(nameof(keySelector));
        
        var knownKeys = new HashSet<TKey>();
        foreach (var element in source)
        {
            if (knownKeys.Add(keySelector(element)))
            {
                yield return element;
            }
        }
    }
    
    public static IEnumerable<IEnumerable<T>> Chunk<T>(this IEnumerable<T> source, int chunkSize)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (chunkSize <= 0) throw new ArgumentException("Chunk size must be greater than 0.", nameof(chunkSize));
        
        using var enumerator = source.GetEnumerator();
        while (enumerator.MoveNext())
        {
            yield return GetChunk(enumerator, chunkSize);
        }
    }
    
    private static IEnumerable<T> GetChunk<T>(IEnumerator<T> enumerator, int chunkSize)
    {
        yield return enumerator.Current;
        
        for (int i = 1; i < chunkSize && enumerator.MoveNext(); i++)
        {
            yield return enumerator.Current;
        }
    }
    
    public static T GetRandomElement<T>(this IEnumerable<T> source)
    {
        if (source.IsNullOrEmpty()) throw new ArgumentException("The collection cannot be empty.", nameof(source));
        
        var random = new Random();
        var list = source.ToList();
        var index = random.Next(0, list.Count);
        return list[index];
    }
    
    public static void ForEach<T>(this IEnumerable<T> source, Action<T> action)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (action == null) throw new ArgumentNullException(nameof(action));
        
        foreach (var item in source)
        {
            action(item);
        }
    }
    
    public static async Task ForEachAsync<T>(this IEnumerable<T> source, Func<T, Task> action)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (action == null) throw new ArgumentNullException(nameof(action));
        
        foreach (var item in source)
        {
            await action(item);
        }
    }
    
    public static async Task ForEachParallelAsync<T>(this IEnumerable<T> source, Func<T, Task> action, int maxDegreeOfParallelism = 0)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (action == null) throw new ArgumentNullException(nameof(action));
        
        var items = source.ToList();
        if (items.Count == 0) return;
        
        if (maxDegreeOfParallelism <= 0)
        {
            maxDegreeOfParallelism = Environment.ProcessorCount;
        }
        
        var tasks = new List<Task>();
        var semaphore = new SemaphoreSlim(maxDegreeOfParallelism);
        
        foreach (var item in items)
        {
            await semaphore.WaitAsync();
            
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    await action(item);
                }
                finally
                {
                    semaphore.Release();
                }
            }));
        }
        
        await Task.WhenAll(tasks);
    }
    
    public static bool ContainsAny<T>(this IEnumerable<T> source, IEnumerable<T> items)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (items == null) throw new ArgumentNullException(nameof(items));
        
        return items.Any(source.Contains);
    }
    
    public static bool ContainsAll<T>(this IEnumerable<T> source, IEnumerable<T> items)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (items == null) throw new ArgumentNullException(nameof(items));
        
        return items.All(source.Contains);
    }
    
    /// <summary>True when both hold the same elements in the same quantities, regardless of order.</summary>
    public static bool HasSameElements<T>(this IEnumerable<T> first, IEnumerable<T> second)
    {
        if (first == null && second == null) return true;
        if (first == null || second == null) return false;
        
        var firstCounts = first.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var secondCounts = second.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        
        if (firstCounts.Count != secondCounts.Count) return false;
        
        foreach (var pair in firstCounts)
        {
            if (!secondCounts.TryGetValue(pair.Key, out int count) || count != pair.Value)
            {
                return false;
            }
        }
        
        return true;
    }
    
    public static int IndexOf<T>(this IEnumerable<T> source, T item)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        
        int index = 0;
        foreach (var sourceItem in source)
        {
            if (EqualityComparer<T>.Default.Equals(sourceItem, item))
            {
                return index;
            }
            index++;
        }
        
        return -1;
    }
    
    public static T ElementAtOrDefault<T>(this IEnumerable<T> source, int index, T defaultValue)
    {
        if (source == null) throw new ArgumentNullException(nameof(source));
        
        if (index < 0) return defaultValue;
        
        int currentIndex = 0;
        foreach (var item in source)
        {
            if (currentIndex == index) return item;
            currentIndex++;
        }
        
        return defaultValue;
    }
}