using System.Threading.Channels;
using LostFoundPetReporter.Services;
namespace LostFoundPetReporter.Services.BackgroundServices
{
    public sealed record ExtFileQueueItem(Report Report, ICollection<string> Base64Files);

    public interface IExtFileQueue
    {
        ValueTask QueueForExtFileAsync(Report report, ICollection<string> Base64Files, CancellationToken cancellationToken);

        ValueTask<ExtFileQueueItem> DequeueAsync(CancellationToken cancellationToken);

    }


    public class ExtFileQueue : IExtFileQueue
    {
        private readonly Channel<ExtFileQueueItem> _queue = Channel.CreateUnbounded<ExtFileQueueItem>();


        public ValueTask QueueForExtFileAsync(Report report, ICollection<string> base64Files, CancellationToken cancellationToken = default)
        {
            var item = new ExtFileQueueItem(report, base64Files ?? Array.Empty<string>());
            return _queue.Writer.WriteAsync(item, cancellationToken);
        }

        public ValueTask<ExtFileQueueItem> DequeueAsync(CancellationToken cancellationToken)
        {
            return _queue.Reader.ReadAsync(cancellationToken);
        }
    }
}