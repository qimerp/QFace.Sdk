namespace QFace.Sdk.Kafka.Models;

public class KafkaProducerConfig
{
    public string BootstrapServers { get; set; } = string.Empty;

    public Dictionary<string, string> ExtraProperties { get; set; } = new();

    public string Acks { get; set; } = "all";
    public int Retries { get; set; } = 3;
    public int BatchSize { get; set; } = 16384;
    public int LingerMs { get; set; } = 5;
    public string CompressionType { get; set; } = "None";

    public int ProducerInstances { get; set; } = 10;
    public int ProducerUpperBound { get; set; } = 100;

    public AutoCreateTopicConfig AutoCreateTopics { get; set; } = new();
}

public class AutoCreateTopicConfig
{
    public bool Enabled { get; set; } = true;
    public int NumberOfPartitions { get; set; } = 3;
    public short ReplicationFactor { get; set; } = 1;
}
