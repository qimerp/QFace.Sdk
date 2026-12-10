using Newtonsoft.Json;
using QFace.Sdk.Kafka.Actors;

namespace QFace.Sdk.Kafka.Services;

public class KafkaProducer : IKafkaProducer, IDisposable
{
    private readonly ILogger<KafkaProducer> _logger;
    private readonly IOptions<KafkaProducerConfig> _config;
    private readonly ActorSystem _actorSystem;
    private readonly IServiceProvider _serviceProvider;
    private IActorRef _producerActor;
    private readonly object _actorLock = new object();

    public KafkaProducer(ILogger<KafkaProducer> logger, 
        IOptions<KafkaProducerConfig> config,
        ActorSystem actorSystem,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _config = config;
        _actorSystem = actorSystem;
        _serviceProvider = serviceProvider;
    }
    
    private void EnsureProducerActor()
    {
        if (_producerActor != null) return;
        
        lock (_actorLock)
        {
            if (_producerActor != null) return;
            
            try
            {
                var actorLogger = _serviceProvider.GetRequiredService<ILogger<KafkaProducerActor>>();
                
                var props = Props.Create(() => new KafkaProducerActor(
                    actorLogger,
                    _config
                ));

                _producerActor = _actorSystem.ActorOf(props, "kafka-producer");
                _logger.LogInformation("Created producer actor successfully");
            }
            catch (InvalidActorNameException)
            {
                _producerActor = _actorSystem.ActorSelection("user/kafka-producer").ResolveOne(TimeSpan.FromSeconds(5)).Result;
                _logger.LogInformation("Using existing producer actor");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize producer actor");
                throw;
            }
        }
    }

    public async Task<DeliveryResult<string, string>> ProduceAsync<T>(string topic, T message, 
        string key = null, int? partition = null)
    {
        try
        {
            EnsureProducerActor();
            
            var produceMessage = new ProduceMessage(message, topic, key, partition);
            
            var result = await _producerActor.Ask<DeliveryResult<string, string>>(produceMessage, TimeSpan.FromSeconds(30));
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to produce message to topic {Topic}", topic);
            throw;
        }
    }

    public async Task<DeliveryResult<string, string>> ProduceAsync<T>(string topic, T message, 
        Func<T, string> keySelector)
    {
        EnsureProducerActor();
        var key = keySelector?.Invoke(message);
        return await ProduceAsync(topic, message, key);
    }

    public async Task<IEnumerable<DeliveryResult<string, string>>> ProduceBatchAsync<T>(string topic, 
        IEnumerable<T> messages, Func<T, string> keySelector = null)
    {
        var results = new List<DeliveryResult<string, string>>();
        
        var tasks = messages.Select(async message =>
        {
            var key = keySelector?.Invoke(message);
            return await ProduceAsync(topic, message, key);
        });
        
        var completedResults = await Task.WhenAll(tasks);
        return completedResults;
    }

    public void Dispose()
    {
    }
}
