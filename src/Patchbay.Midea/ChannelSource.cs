namespace Patchbay.Midea;

using System.Threading.Channels;
using Akka.Streams;
using Akka.Streams.Stage;

internal sealed class ChannelSource<T> : GraphStage<SourceShape<T>>
{
    private readonly ChannelReader<T> _reader;
    private readonly Outlet<T> _out = new("ChannelSource.out");

    public ChannelSource(ChannelReader<T> reader) => _reader = reader;

    public override SourceShape<T> Shape => new(_out);

    protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes)
        => new Logic(this);

    private sealed class Logic : OutGraphStageLogic
    {
        private readonly ChannelSource<T> _stage;
        private readonly Action<T> _onItem;
        private readonly Action _onComplete;
        private readonly Action<Exception> _onFailure;

        public Logic(ChannelSource<T> stage) : base(stage.Shape)
        {
            _stage = stage;
            _onItem = GetAsyncCallback<T>(item => Push(_stage._out, item));
            _onComplete = GetAsyncCallback(() => Complete(_stage._out));
            _onFailure = GetAsyncCallback<Exception>(ex => Fail(_stage._out, ex));
            SetHandler(stage._out, this);
        }

        public override void OnPull() => ReadNext();

        private async void ReadNext()
        {
            try
            {
                if (await _stage._reader.WaitToReadAsync())
                {
                    if (_stage._reader.TryRead(out var item))
                    {
                        _onItem(item!);
                        return;
                    }
                }

                _onComplete();
            }
            catch (ChannelClosedException)
            {
                _onComplete();
            }
            catch (Exception ex)
            {
                _onFailure(ex);
            }
        }
    }
}
