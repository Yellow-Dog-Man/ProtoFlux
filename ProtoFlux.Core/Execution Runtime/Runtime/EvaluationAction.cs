namespace ProtoFlux.Runtimes.Execution
{
    /// <summary>
    /// a single step within an <see cref="EvaluateSequence{C}"/>
    /// </summary>
    /// <typeparam name="C">expected execution context type</typeparam>
    internal readonly struct EvaluationAction<C>
        where C : ExecutionContext
    {
        /// <summary>
        /// action to be run
        /// </summary>
        public readonly IExecutionNode<C> node;
        /// <summary>
        /// auxiliary information about how the stack is used when running the action
        /// </summary>
        public readonly ExecutionContext.StackLayout stackLayout;

        public EvaluationAction(IExecutionNode<C> node, short[] stackLayout, short valueSize, short objectSize)
        {
            this.node = node;
            this.stackLayout = new ExecutionContext.StackLayout(stackLayout, valueSize, objectSize);
        }

        public EvaluationAction(IExecutionNode<C> node)
        {
            this.node = node;
            this.stackLayout = default;
        }

        public override string ToString() => $"Eval: {node}. StackLayout: {stackLayout}";
    }
}
