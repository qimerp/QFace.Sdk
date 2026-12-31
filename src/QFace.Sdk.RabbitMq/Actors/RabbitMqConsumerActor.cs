namespace QFace.Sdk.RabbitMq.Actors
{
    internal class RabbitMqConsumerActor : BaseActor
    {
        private readonly ILogger<RabbitMqConsumerActor> _logger;
        private readonly RabbitMqOptions _options;
        /// <summary>
        /// Root service provider (not scoped). Actors are long-lived and create scopes manually when needed.
        /// </summary>
        private readonly IServiceProvider _serviceProvider;
        private readonly ConsumerMetadata _consumerMetadata;
        private IConnection? _connection;
        private IModel? _channel;
        private ICancelable? _timer;
        private int _failures;
        private readonly Func<IConnection> _connect;
        private readonly bool _shared;
        private sealed record Connect;
        private sealed record Lost(IModel Channel);

        /// <summary>
        /// Initializes a new instance of RabbitMqConsumerActor.
        /// Note: Uses IServiceProvider (root, not scoped) to create scopes manually when processing messages.
        /// </summary>
        public RabbitMqConsumerActor(
            ILogger<RabbitMqConsumerActor> logger,
            IOptions<RabbitMqOptions> options,
            IServiceProvider serviceProvider, // Root service provider - actors are long-lived
            ConsumerMetadata consumerMetadata)
        {
            _logger = logger;
            _options = options.Value;
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _consumerMetadata = consumerMetadata;

            _connect = () =>
            {
                var factory = ConnectionFactoryHelper.CreateConnectionFactory(_options);
                // Only the actor may replace a subscription and its delivery-tag namespace.
                factory.AutomaticRecoveryEnabled = false;
                return factory.CreateConnection();
            };
            Receive<Connect>(_ => Subscribe());
            Receive<Lost>(lost => Recover(lost.Channel));
            ReceiveAsync<ConsumeMessage>(HandleConsumeMessage);
            Self.Tell(new Connect());
        }

        public RabbitMqConsumerActor(ILogger<RabbitMqConsumerActor> logger,
            IOptions<RabbitMqOptions> options, IServiceProvider services, ConsumerMetadata metadata,
            Func<IConnection> connect) : this(logger, options, services, metadata) => _connect = connect;

        public RabbitMqConsumerActor(ILogger<RabbitMqConsumerActor> logger,
            IOptions<RabbitMqOptions> options, IServiceProvider services, ConsumerMetadata metadata,
            ConsumerConnection pool) : this(logger, options, services, metadata, pool.Get) => _shared = true;

        private void Subscribe()
        {
            if (_channel != null) return;
            try
            {
                _connection = _connect();
                _channel = _connection.CreateModel();
                DeclareTopology();
                var channel = _channel;
                var self = Self;
                var consumer = new EventingBasicConsumer(channel);
                var lost = new Lost(channel);
                channel.ModelShutdown += (_, _) => self.Tell(lost);
                consumer.ConsumerCancelled += (_, _) => self.Tell(lost);
                consumer.Shutdown += (_, _) => self.Tell(lost);
                // RabbitMQ owns the buffer only until the callback returns.
                consumer.Received += (_, args) =>
                    self.Tell(new ConsumeMessage(channel, args.DeliveryTag, args.Body.ToArray()));
                channel.BasicConsume(_consumerMetadata.TopicAttribute.QueueName, false, consumer);
                _failures = 0;
                _logger.LogInformation("Subscribed to {Queue}", _consumerMetadata.TopicAttribute.QueueName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Subscription failed for {Queue} ({Reason})",
                    _consumerMetadata.TopicAttribute.QueueName, ex.GetType().Name);
                Retry();
            }
        }

        private void Recover(IModel channel)
        {
            if (ReferenceEquals(channel, _channel)) Retry();
        }

        private void Retry()
        {
            Release();
            if (!_options.AutomaticRecoveryEnabled && _failures >= _options.RetryCount)
            {
                _logger.LogError("Recovery disabled for {Queue}", _consumerMetadata.TopicAttribute.QueueName);
                return;
            }
            var delay = Math.Min(60000L, (long)Math.Clamp(_options.RetryIntervalMs, 100, 60000) << _failures);
            _failures = Math.Min(_failures + 1, 10);
            _timer?.Cancel();
            _logger.LogWarning("Resubscribing to {Queue} in {Delay} ms", _consumerMetadata.TopicAttribute.QueueName, delay);
            _timer = Context.System.Scheduler.ScheduleTellOnceCancelable(
                TimeSpan.FromMilliseconds(delay), Self, new Connect(), Self);
        }

        private void DeclareTopology()
        {
            ArgumentNullException.ThrowIfNull(_channel);
            ArgumentNullException.ThrowIfNull(_connection);
            var exchangeName = _consumerMetadata.TopicAttribute.ExchangeName;
            if (_options.PassiveExchange)
            {
                // Check if exchange exists with passive declare
                try
                {
                    _logger.LogInformation(
                        $"[RabbitMQ] Checking if exchange '{exchangeName}' exists (passive mode)");
                    _channel.ExchangeDeclarePassive(exchangeName);
                    _logger.LogInformation($"[RabbitMQ] Exchange '{exchangeName}' exists");
                }
                catch (RabbitMQ.Client.Exceptions.OperationInterruptedException ex) when (ex.ShutdownReason?.ReplyCode == 404)
                {
                    _logger.LogInformation(
                        $"[RabbitMQ] Exchange '{exchangeName}' doesn't exist, will create it");

                    // Need to recreate channel since it's closed after a passive declare failure
                    _channel?.Dispose();
                    _channel = _connection.CreateModel();

                    _channel.ExchangeDeclare(
                        exchange: exchangeName,
                        type: _options.ExchangeType,
                        durable: true,
                        autoDelete: false
                    );
                    _logger.LogInformation($"[RabbitMQ] Successfully created exchange '{exchangeName}'");
                }
            }
            else
            {
                // Just try to create the exchange directly (will verify if it exists with correct settings)
                _logger.LogInformation($"[RabbitMQ] Creating exchange '{exchangeName}' if needed");
                _channel.ExchangeDeclare(
                    exchange: exchangeName,
                    type: _options.ExchangeType,
                    durable: true,
                    autoDelete: false
                );
                _logger.LogInformation($"[RabbitMQ] Exchange '{exchangeName}' is ready");
            }

            // Rest of the initialization code...
            var queueName = string.IsNullOrEmpty(_consumerMetadata.TopicAttribute.QueueName)
                ? $"{_consumerMetadata.ConsumerType.Name}_{_consumerMetadata.HandlerMethod.Name}_queue"
                : _consumerMetadata.TopicAttribute.QueueName;

            _logger.LogInformation($"[RabbitMQ] Using queue name: '{queueName}'");

            _channel.QueueDeclare(
                queue: queueName,
                durable: _consumerMetadata.TopicAttribute.Durable,
                exclusive: false,
                autoDelete: _consumerMetadata.TopicAttribute.AutoDelete
            );

            var routingKey = _options.ExchangeType == ExchangeType.Fanout
                ? ""
                : _consumerMetadata.TopicAttribute.RoutingKey;

            _channel.QueueBind(
                queue: queueName,
                exchange: exchangeName,
                routingKey: routingKey
            );

            _channel.BasicQos(
                prefetchSize: 0,
                prefetchCount: (ushort)_consumerMetadata.TopicAttribute.PrefetchCount,
                global: false
            );

            _consumerMetadata.TopicAttribute.QueueName = queueName;

            _logger.LogInformation(
                $"[RabbitMQ] Consumer actor initialized for queue '{queueName}' with routing key '{routingKey}' on exchange '{exchangeName}'");
        }

        private async Task HandleConsumeMessage(ConsumeMessage message)
        {
            if (!ReferenceEquals(message.Channel, _channel)) return;
            if (!message.Channel.IsOpen) { Recover(message.Channel); return; }
            var queue = _consumerMetadata.TopicAttribute.QueueName;

            try
            {
                var messageBody = Encoding.UTF8.GetString(message.Body);
                using (var scope = _serviceProvider.CreateScope())
                {
                    try
                    {
                        _logger.LogDebug(
                            $"[RabbitMQ] Creating instance of consumer type '{_consumerMetadata.ConsumerType.FullName}'");
                        var handlerInstance = scope.ServiceProvider.GetRequiredService(_consumerMetadata.ConsumerType);
                        _logger.LogDebug($"[RabbitMQ] Successfully created consumer instance");

                        var parameterType = _consumerMetadata.HandlerMethod.GetParameters().FirstOrDefault()
                            ?.ParameterType;
                        if (parameterType != null)
                        {
                            _logger.LogDebug($"[RabbitMQ] Deserializing message to type '{parameterType.Name}'");

                            var typedMessage = JsonConvert.DeserializeObject(messageBody, parameterType);
                            _logger.LogDebug($"[RabbitMQ] Successfully deserialized message");

                            _logger.LogDebug(
                                $"[RabbitMQ] Invoking handler method '{_consumerMetadata.HandlerMethod.Name}'");
                            var task = (Task?)_consumerMetadata.HandlerMethod.Invoke(handlerInstance,
                                new[] { typedMessage });
                            if (task != null)
                            {
                                _logger.LogDebug($"[RabbitMQ] Awaiting handler task completion");
                                await task;
                                _logger.LogDebug($"[RabbitMQ] Handler task completed successfully");
                            }
                        }
                        else
                        {
                            _logger.LogWarning(
                                $"[RabbitMQ] Handler method '{_consumerMetadata.HandlerMethod.Name}' has no parameters");
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex,
                            $"[RabbitMQ] Error creating or invoking consumer '{_consumerMetadata.ConsumerType.Name}'");
                        throw;
                    }
                }

            }
            catch (Exception ex)
            {
                _logger.LogError("Handler failed for {Queue} ({Reason})", queue, ex.GetType().Name);
                try { message.Channel.BasicNack(message.DeliveryTag, false, true); }
                catch (Exception) { Recover(message.Channel); }
                return;
            }

            try { message.Channel.BasicAck(message.DeliveryTag, false); }
            catch (Exception) { Recover(message.Channel); return; }
            _logger.LogInformation("Successfully processed message from queue {Queue}", queue);
        }

        private void Release()
        {
            var channel = _channel;
            var connection = _connection;
            _channel = null;
            _connection = null;
            try { channel?.Dispose(); }
            catch (Exception ex) { _logger.LogDebug("Channel disposal failed ({Reason})", ex.GetType().Name); }
            try { if (!_shared) connection?.Dispose(); }
            catch (Exception ex) { _logger.LogDebug("Connection disposal failed ({Reason})", ex.GetType().Name); }
        }

        protected override void PostStop()
        {
            _timer?.Cancel();
            Release();
            base.PostStop();
        }
    }
}
