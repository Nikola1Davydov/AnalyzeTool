namespace AnalyseTool.Sdk
{
    /// <summary>
    /// A command with typed input and result: the host reads the payload into <typeparamref name="TRequest"/>
    /// and publishes the JSON schemas of both types, so <see cref="RevitCommandAttribute.InputType"/> and
    /// <see cref="RevitCommandAttribute.OutputType"/> need not be set and cannot disagree with the code.
    /// Everything <see cref="IRevitTask"/> says applies; that interface stays for commands that read the
    /// payload themselves.
    /// </summary>
    /// <typeparam name="TRequest">What the caller sends: a small class or record with only those fields. Without a
    /// payload its members have their defaults.</typeparam>
    /// <typeparam name="TResult">What the caller gets, with the property names as written.</typeparam>
    public abstract class RevitTask<TRequest, TResult> : IRevitTask
        where TRequest : class
    {
        /// <summary>
        /// Runs the command. Touch the Revit model only inside <see cref="IRevitContext.RunInRevitAsync{T}"/>.
        /// Throw to report an error.
        /// </summary>
        /// <param name="request">The payload of the caller; never null.</param>
        /// <param name="revitContext">The Revit-thread marshaller, and the raw payload.</param>
        /// <param name="cancellationToken">Cancellation for the command.</param>
        protected abstract Task<TResult> ExecuteAsync(TRequest request, IRevitContext revitContext, CancellationToken cancellationToken);

        async Task<object?> IRevitTask.ExecuteAsync(IRevitContext revitContext, CancellationToken cancellationToken) =>
            await ExecuteAsync(revitContext.Payload.AsRequest<TRequest>(), revitContext, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// A command without input and with a typed result: <see cref="RevitTask{TRequest, TResult}"/> for a caller
    /// that sends nothing.
    /// </summary>
    /// <typeparam name="TResult">What the caller gets, with the property names as written.</typeparam>
    public abstract class RevitTask<TResult> : IRevitTask
    {
        /// <summary>
        /// Runs the command. Touch the Revit model only inside <see cref="IRevitContext.RunInRevitAsync{T}"/>.
        /// Throw to report an error.
        /// </summary>
        /// <param name="revitContext">The Revit-thread marshaller.</param>
        /// <param name="cancellationToken">Cancellation for the command.</param>
        protected abstract Task<TResult> ExecuteAsync(IRevitContext revitContext, CancellationToken cancellationToken);

        async Task<object?> IRevitTask.ExecuteAsync(IRevitContext revitContext, CancellationToken cancellationToken) =>
            await ExecuteAsync(revitContext, cancellationToken).ConfigureAwait(false);
    }
}
