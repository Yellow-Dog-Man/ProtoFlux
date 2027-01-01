using System.Collections.Generic;
using System.Linq;

namespace ProtoFlux.Runtimes.Execution
{
    internal class EvaluationAnalysisContext<C>
        where C : ExecutionContext
    {
        public ExecutionRuntime<C> Runtime { get; private set; }

        HashSet<EvaluationSequence<C>> processedSequences = new HashSet<EvaluationSequence<C>>();
        HashSet<EvaluationSequence<C>> unprocessedSequences = new HashSet<EvaluationSequence<C>>();
        HashSet<IExecutionNode<C>> globalEvaluatedNodes = new HashSet<IExecutionNode<C>>();
        HashSet<IExecutionNode<C>> sequenceEvaluatedNodes = new HashSet<IExecutionNode<C>>();
        HashSet<IExecutionNode<C>> localNodes = new HashSet<IExecutionNode<C>>();

        public EvaluationAnalysisContext(ExecutionRuntime<C> runtime)
        {
            this.Runtime = runtime;
        }

        private bool BeginSequence(EvaluationSequence<C> sequence)
        {
            if (!processedSequences.Add(sequence))
                return false;
            unprocessedSequences.Remove(sequence);
            sequenceEvaluatedNodes.Clear();

            return true;
        }

        public void AddSequence(EvaluationSequence<C> sequence)
        {
            if (!processedSequences.Contains(sequence))
            {
                unprocessedSequences.Add(sequence);
            }
        }

        public bool MarkNodeEvaluated(IExecutionNode<C> node, EvaluationSequence<C> sequence)
        {
            // Multi-evaluated nodes within the same sequence are mostly left for the sequence to handle
            // We don't need to split the sequences, but we still need to track it as multi-evaluated node
            // in order to allocate stack space for it
            if (!sequenceEvaluatedNodes.Add(node))
            {
                localNodes.Add(node);
                return true;
            }

            if (!globalEvaluatedNodes.Add(node))
            {
                // another evaluation sequence has already evaluated this node, must split the evaluation at this point
                var splitSequence = Runtime.EnsureSequence(node);

                // since it's evaluated from multiple sources, this sequence must be made static
                splitSequence.MarkLocal();

                // remember sequence for further processing
                AddSequence(splitSequence);

                localNodes.Add(node);

                // already analyzed within other sequence
                return true;
            }

            // Hasn't been evaluated yet
            return false;
        }

        public void MarkLocal(IExecutionNode<C> node) => localNodes.Add(node);

        public void RunAnalysis()
        {
            while (unprocessedSequences.Count > 0)
            {
                foreach (var sequence in unprocessedSequences.ToList())
                {
                    if (BeginSequence(sequence))
                        sequence.Analyze(this);
                }
            }
        }

        public IEnumerable<IExecutionNode<C>> LocalNodes => localNodes;
    }
}
