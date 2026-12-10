namespace QFace.Sdk.ActorSystems.Coordinator;

    public static class CoordinationMessages
    {
        public class Initialize
        {
            public Initialize() { }
        }

        public class DistributeWork
        {
            public object WorkItem { get; }
            
            /// <summary>Null sends the result to the original sender.</summary>
            public IActorRef? RespondTo { get; set; }

            public DistributeWork(object workItem)
            {
                WorkItem = workItem;
            }
        }

        public class WorkCompleted
        {
            public object Result { get; }
            
            public Guid WorkId { get; }

            public WorkCompleted(object result, Guid workId)
            {
                Result = result;
                WorkId = workId;
            }
        }

        public class CheckHealth { }

        public class Ping { }

        public class Pong { }
    }