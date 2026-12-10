namespace QFace.Sdk.Kafka.Services;

public interface IKafkaProducer
{
    Task<DeliveryResult<string, string>> ProduceAsync<T>(string topic, T message, 
        string key = null, int? partition = null);
    
    Task<DeliveryResult<string, string>> ProduceAsync<T>(string topic, T message, 
        Func<T, string> keySelector);
    
    Task<IEnumerable<DeliveryResult<string, string>>> ProduceBatchAsync<T>(string topic, 
        IEnumerable<T> messages, Func<T, string> keySelector = null);
}
