namespace Patchbay.Midea;

using System.Threading.Channels;
using Akka.Streams;
using Akka.Streams.Stage;

internal sealed class ChannelSink<T> : GraphStage<SinkShape<T>>
{
    private readonly ChannelWriter<T> _writer;
    private readonly bool _isOwner;
    private readonly Inlet<T> _in = new("ChannelSink.in");

    public ChannelSink(ChannelWriter<T> writer, bool isOwner = false)
    {
        _writer = writer;
        _isOwner = isOwner;
    }

    public override SinkShape<T> Shape => new(_in);

    protected override GraphStageLogic CreateLogic(Attributes inheritedAttributes)
        => new Logic(this);

    private sealed class Logic : InGraphStageLogic
    {
        private readonly ChannelSink<T> _stage;

        public Logic(ChannelSink<T> stage) : base(stage.Shape)
        {
            _stage = stage;
            SetHandler(stage._in, this);
        }

        public override void PreStart() => Pull(_stage._in);

        public override void OnPush()
        {
            _stage._writer.TryWrite(Grab(_stage._in));
            Pull(_stage._in);
        }

        public override void OnUpstreamFinish()
        {
            if (_stage._isOwner) _stage._writer.TryComplete();
            CompleteStage();
        }

        public override void OnUpstreamFailure(Exception e)
        {
            if (_stage._isOwner) _stage._writer.TryComplete(e);
            FailStage(e);
        }
    }
}
