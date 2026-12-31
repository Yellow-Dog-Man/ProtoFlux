using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using ProtoFlux.Core;

namespace ProtoFlux.Runtimes.Execution
{
    public interface IExecutionRuntime
    {
        T EvaluateValue<T>(IOutput output, ExecutionContext context) where T : unmanaged;
        T EvaluateObject<T>(IOutput output, ExecutionContext context);
        void SetValue<T>(IOutput output, T value, ExecutionContext context) where T : unmanaged;
        void SetObject<T>(IOutput output, T value, ExecutionContext context);
        void Execute(ISyncOperation action, ExecutionContext context);
        Task ExecuteAsync(IOperation action, ExecutionContext context);
        void ClearEvaluationCache(ExecutionContext context);

        bool RequiresScopeData { get; }
        int ValueStoreSize { get;  }
        int ObjectStoreSize { get; }
        int TotalValueStackSize { get; }
        int TotalObjectStackSize { get; }

        IEnumerable<IExecutionNode> Nodes { get; }

        string GetEvaluationSequenceDebug(IOutput output);
    }

    public class ExecutionRuntime<C> : NodeRuntime<IExecutionNode<C>>, IExecutionRuntime
        where C : ExecutionContext
    {
        public bool RequiresScopeData => _requiresScopeData;
        public int ValueStoreSize => _valueStoresSize;
        public int ObjectStoreSize => _objectStoresSize;

        public int TotalValueStackSize => _localValueStackSize + _evaluationFlagsSize;
        public int TotalObjectStackSize => _localObjectStackSize;

        IEnumerable<IExecutionNode> IExecutionRuntime.Nodes => this.Nodes;


        // Evaluation sequences within this group
        EvaluationSequence<C> _exportsEvaluationSequence;
        Dictionary<IExecutionNode<C>, EvaluationSequence<C>> evaluationSequences = new Dictionary<IExecutionNode<C>, EvaluationSequence<C>>();
        List<int> importsMapping = new List<int>();
        Dictionary<IOutput, int> localValueMapping = new Dictionary<IOutput, int>();
        Dictionary<IExecutionNode<C>, LocalNodeData> localNodes = new Dictionary<IExecutionNode<C>, LocalNodeData>();

        Dictionary<IOperation, IOperationSequence<C>> operationSequences = new Dictionary<IOperation, IOperationSequence<C>>();

        // Stack frame layout of this group
        int _evaluationFlagsSize = 0;
        int _localValueStackSize = 0;
        int _localObjectStackSize = 0;

        int _valueLocalsSize = 0;
        int _objectLocalsSize = 0;

        bool _requiresScopeData;

        int _valueStoresSize = 0;
        int _objectStoresSize = 0;

        public override Type GetCompatibleNodeType(Type type)
        {
            // if the type accepts the execution context as generic parameter, make sure it gets instantiated
            if (type.ContainsGenericParameters)
            {
                var args = type.GetGenericArguments();
                var contextType = typeof(C);

                for (int i = 0; i < args.Length; i++)
                {
                    if (!args[i].IsGenericParameter)
                        continue;

                    var constraints = args[i].GetGenericParameterConstraints();

                    if(constraints.Length > 0 && constraints.All(c => c.IsAssignableFrom(contextType)))
                    {
                        args[i] = contextType;
                        type = type.GetGenericTypeDefinition().MakeGenericType(args);
                        break;
                    }
                }
            }

            return base.GetCompatibleNodeType(type);
        }

        public T EvaluateValue<T>(IOutput output, ExecutionContext context)
            where T : unmanaged
        {
            if (output.OwnerNode is DataImportNode)
            {
                // it's an import
                return context.Values.Read<T>(GetLocalValueMapping(output));
            }

            // dynamic evaluation will mark the evaluation as dirty
            MarkEvaluationDirty(context);

            var typedContext = (C)context;

            if (!evaluationSequences.TryGetValue((IExecutionNode<C>)output.OwnerNode, out var sequence))
                throw new InvalidOperationException("No evaluation sequence found for output: " + output + " on node: " + output.OwnerNode);

            var layout = context.stackLayout;

            try
            {
                return sequence.EvaluateValue<T>(output, typedContext);
            }
            finally
            {
                context.stackLayout = layout;
            }
        }

        public T EvaluateObject<T>(IOutput output, ExecutionContext context)
        {
            if (output.OwnerNode is DataImportNode)
            {
                // it's an import
                return context.Objects.Read<T>(GetLocalValueMapping(output));
            }

            // dynamic evaluation will mark the evaluation as dirty
            MarkEvaluationDirty(context);

            var typedContext = (C)context;

            var sequence = evaluationSequences[(IExecutionNode<C>)output.OwnerNode];

            var layout = context.stackLayout;

            try
            {
                return sequence.EvaluateObject<T>(output, typedContext);
            }
            finally
            {
                context.stackLayout = layout;
            }
        }

        internal void EvaluateValueToStack<T>(IOutput output, C context)
            where T : unmanaged
        {
            MarkEvaluationDirty(context);

            var sequence = evaluationSequences[(IExecutionNode<C>)output.OwnerNode];
            sequence.EvaluateValueToStack<T>(output, context);
        }

        internal void EvaluateObjectToStack<T>(IOutput output, C context)
        {
            MarkEvaluationDirty(context);

            var sequence = evaluationSequences[(IExecutionNode<C>)output.OwnerNode];
            sequence.EvaluateObjectToStack<T>(output, context);
        }

        public void SetValue<T>(IOutput output, T value, ExecutionContext context)
            where T : unmanaged
        {
            var mapping = localValueMapping[output];
            context.Values.Write(mapping, value);
        }

        public void SetObject<T>(IOutput output, T value, ExecutionContext context)
        {
            var mapping = localValueMapping[output];
            context.Objects.Write(mapping, value);
        }

        public void Execute(ISyncOperation action, ExecutionContext context)
        {
            var typedContext = (C)context;

            typedContext.EnterExecution();

            ExecuteSequence(action, typedContext);

            typedContext.ExitExecution();
        }

        public async Task ExecuteAsync(IOperation operation, ExecutionContext context)
        {
            var typedContext = (C)context;

            await typedContext.TryEnterAsyncExecution();

            await ExecuteAsyncSequence(operation, typedContext);

            typedContext.ExitExecution();
        }

        public void Rebuild()
        {
            // clear existing data first
            _exportsEvaluationSequence = null;
            evaluationSequences.Clear();
            localValueMapping.Clear();
            importsMapping.Clear();
            localNodes.Clear();
            _evaluationFlagsSize = 0;
            _localValueStackSize = 0;
            _localObjectStackSize = 0;

            _valueLocalsSize = 0;
            _objectLocalsSize = 0;

            _requiresScopeData = false;

            _valueStoresSize = 0;
            _objectStoresSize = 0;

            operationSequences.Clear();

            ClearQueryCaches();

            // build action sequences
            for(int i = 0; i < ImpulseImportsCount; i++)
            {
                var operation = GetImpulseImport(i);

                switch(operation)
                {
                    case ISyncOperation syncOperation:
                        operationSequences.Add(syncOperation, new SyncOperationSequence<C>(this, syncOperation));
                        break;

                    case IAsyncOperation asyncOperation:
                        operationSequences.Add(asyncOperation, new AsyncOperationSequence<C>(this, asyncOperation));
                        break;

                    case null:
                        break;

                    default:
                        throw new NotImplementedException("Unsupported operation type: " + operation?.GetType());
                }                    
            }

            var analysisContext = new EvaluationAnalysisContext<C>(this);

            // map locals and stores first
            foreach (var node in Nodes)
            {
                if (node.FixedGlobalRefCount > 0)
                    _requiresScopeData = true;

                for (int i = 0; i < node.FixedLocalsCount; i++)
                {
                    switch (node.GetLocalDataClass(i))
                    {
                        case DataClass.Value:
                            var size = node.GetValueLocalSize(i);
                            node.SetLocalOffset(i, _valueLocalsSize);
                            _valueLocalsSize += size;
                            break;

                        case DataClass.Object:
                            node.SetLocalOffset(i, _objectLocalsSize);
                            _objectLocalsSize++;
                            break;

                        default:
                            throw new NotImplementedException("Unknown data class");
                    }
                }

                node.ValueStoreStartOffset = int.MinValue;
                node.ObjectStoreStartOffset = int.MinValue;

                for (int i = 0; i < node.FixedStoresCount; i++)
                {
                    switch(node.GetStoreDataClass(i))
                    {
                        case DataClass.Value:
                            if(node.ValueStoreStartOffset < 0)
                                node.ValueStoreStartOffset = _valueStoresSize;

                            var size = node.GetValueStoreSize(i);
                            node.SetStoreOffset(i, _valueStoresSize);
                            _valueStoresSize += size;
                            break;

                        case DataClass.Object:
                            if (node.ObjectStoreStartOffset < 0)
                                node.ObjectStoreStartOffset = _objectStoresSize;

                            node.SetStoreOffset(i, _objectStoresSize);
                            _objectStoresSize++;
                            break;

                        default:
                            throw new NotImplementedException("Unknown data class");
                    }
                }
            }

            _localValueStackSize = _valueLocalsSize;
            _localObjectStackSize = _objectLocalsSize;

            // If it has any stores, scope data is required
            _requiresScopeData |= _valueStoresSize > 0;
            _requiresScopeData |= _objectStoresSize > 0;

            // map imports
            for (int i = 0; i < DataImportsCount; i++)
            {
                var import = GetImport(i);

                switch(import.OutputDataClass)
                {
                    case DataClass.Value:
                        var size = ExecutionHelper.SizeOf(import.OutputType);
                        localValueMapping.Add(import, _localValueStackSize);
                        importsMapping.Add(_localValueStackSize);
                        _localValueStackSize += size;
                        break;

                    case DataClass.Object:
                        localValueMapping.Add(import, _localObjectStackSize);
                        importsMapping.Add(_localObjectStackSize);
                        _localObjectStackSize++;
                        break;
                }
            }

            // Go through other runtimes and ensure local seqeuences for any entry points to execution runtime
            foreach(var runtime in Group.Runtimes)
            {
                if (runtime == this)
                    continue;

                for(int i = 0; i < runtime.NodeCount; i++)
                {
                    var node = runtime.GetNodeGeneric(i);
                    var metadata = node.Metadata;

                    for(int j = 0; j < metadata.FixedInputCount; j++)
                    {
                        if (!(metadata.FixedInputs[j].CrossRuntime is ExecutionInputAttribute))
                            continue;

                        // It's entry point to the execution runtime, check the source
                        var source = node.GetInputSource(j);

                        if (source == null)
                            continue;

                        // if it doesn't belong to this runtime, ignore
                        if (source.OwnerNode.Runtime != this)
                            continue;

                        var executionNode = (IExecutionNode<C>)source.OwnerNode;

                        var sequence = EnsureSequence(executionNode);

                        if (runtime is IExecutionRuntimeInterop interop && interop.InputNodesMustBeLocal)
                        {
                            analysisContext.MarkLocal(executionNode);
                            sequence.MarkLocal();
                        }
                    }
                }
            }

            int maxImpulseCount = 0;

            foreach (var node in Nodes)
                maxImpulseCount = Math.Max(maxImpulseCount, node.ImpulseCount);

            Span<bool> splitFlow = stackalloc bool[maxImpulseCount];

            // Go through all nodes and generate sequences for all conditional inputs
            int nodeIndex = 0;

            foreach(var node in Nodes)
            {
                node.IndexInGroup = nodeIndex++;

                for (int i = 0; i < node.InputCount; i++)
                {
                    if (!node.IsInputConditional(i))
                        continue;

                    var source = node.GetInputSource(i);

                    if (source == null || source.OwnerNode is DataImportNode)
                        continue;

                    EnsureSequence((IExecutionNode<C>)source.OwnerNode);
                }

                // check if it has any explicit outputs and then mark it as local
                for(int i = 0; i < node.OutputCount; i++)
                    if(!node.IsOutputImplicit(i))
                    {
                        analysisContext.MarkLocal(node);
                        break;
                    }

                // operation sequences need to be built for any sites where execution will start:
                // Calls - those are always called dynamically
                // Multiple Continuations - if node has multiple continuations, it will branch off
                // Sync <---> Async transitions - if the flow transitions from one to the other, it needs to be split into separate sequences
                for (int i = 0; i < node.ImpulseCount; i++)
                    splitFlow[i] = false;

                // Determine which impulses need the flow split
                for(int i = 0; i < node.ImpulseCount; i++)
                { 
                    if(node.GetImpulseType(i) != ImpulseType.Continuation)
                        splitFlow[i] = true;
                }

                for(int o = 0; o < node.OperationCount; o++)
                {
                    if (node.OperationHasSingleContinuation(o) && !node.OperationHasSyncAsyncTransition(o))
                        continue;

                    // Mark all the impulses that it can continue to for flow splitting
                    for(int i = 0; i < node.ImpulseCount; i++)
                    {
                        if (splitFlow[i])
                            continue;

                        if (node.CanOperationContinueTo(o, node.GetImpulseName(i)))
                            splitFlow[i] = true;
                    }
                }

                for (int i = 0; i < node.ImpulseCount; i++)
                {
                    if (!splitFlow[i])
                        continue;

                    var target = node.GetImpulseTarget(i);

                    switch (target)
                    {
                        case ISyncOperation syncOperation:
                            if (!operationSequences.ContainsKey(syncOperation))
                                operationSequences.Add(syncOperation, new SyncOperationSequence<C>(this, syncOperation));
                            break;

                        case IAsyncOperation asyncOperation:
                            if (!operationSequences.ContainsKey(asyncOperation))
                                operationSequences.Add(asyncOperation, new AsyncOperationSequence<C>(this, asyncOperation));
                            break;

                        case null:
                            break;

                        default:
                            throw new NotImplementedException("Unsupported operation type: " + target.GetType());
                    }

                    if (target == null)
                        continue;
                }

                // Generate explicit sequences for all inputs for impulse targets
                if (node.OperationCount > 0)
                { 
                    for (int i = 0; i < node.InputCount; i++)
                    {
                        var target = node.GetInputSource(i);

                        if (target == null || target.OwnerNode is DataImportNode)
                            continue;

                        EnsureSequence((IExecutionNode<C>)target.OwnerNode);
                    }
                }
            }
            
            // Build evaluation roots for exports
            _exportsEvaluationSequence = new EvaluationSequence<C>(this, DataExports.ToList());
            analysisContext.BeginSequence(_exportsEvaluationSequence);
            _exportsEvaluationSequence.Analyze(analysisContext);

            var sequenceList = evaluationSequences.Values.ToList();

            foreach(var sequence in sequenceList)
            {
                if(analysisContext.BeginSequence(sequence))
                    sequence.Analyze(analysisContext);
            }

            foreach (var node in analysisContext.LocalNodes)
                MapLocalNode(node);

            int evaluationFlagCount = localNodes.Count;

            // account for the global evaluation dirty flag
            if (evaluationFlagCount > 0)
                evaluationFlagCount++;

            _evaluationFlagsSize = ((evaluationFlagCount + 31) / 32) * 4;

            var buildContext = new EvaluationBuildContext<C>();

            _exportsEvaluationSequence.Build(buildContext);

            foreach (var sequence in evaluationSequences)
            {
                buildContext.ClearEvaluated();
                sequence.Value.Build(buildContext);
            }

            // We must cache them, because if any operations end up getting aliased, the same
            // operation sequences will be added to the lists
            var operationsToBuild = operationSequences.Values.ToList();

            foreach (var sequence in operationsToBuild)
                sequence.Build();
        }

        void MapLocalNode(IExecutionNode<C> node)
        {
            int valueStart = -1;
            int valueSize = 0;
            int objectStart = -1;
            int objectSize = 0;

            bool isImplicit = true;

            for (int i = 0; i < node.OutputCount; i++)
            {
                var typeClass = node.GetOutputTypeClass(i);
                var output = node.GetOutput(i);

                if (isImplicit && !node.IsOutputImplicit(i))
                    isImplicit = false;

                switch (typeClass)
                {
                    case DataClass.Value:
                        var size = node.GetValueOutputSize(i);

                        if (valueStart < 0)
                            valueStart = _localValueStackSize;

                        valueSize += size;

                        localValueMapping.Add(output, _localValueStackSize);
                        _localValueStackSize += size;

                        break;

                    case DataClass.Object:
                        if (objectStart < 0)
                            objectStart = _localObjectStackSize;

                        objectSize++;

                        localValueMapping.Add(output, _localObjectStackSize);
                        _localObjectStackSize++;
                        break;

                    default:
                        throw new NotImplementedException("Unsupported output type class: " + typeClass);
                }
            }

            localNodes.Add(node, new LocalNodeData(localNodes.Count + 1, isImplicit, valueStart, valueSize, objectStart, objectSize));
        }

        internal EvaluationSequence<C> EnsureSequence(IExecutionNode<C> node)
        {
            if (evaluationSequences.TryGetValue(node, out var sequence))
                return sequence;

            sequence = new EvaluationSequence<C>(this, node, evaluationSequences.Count);
            evaluationSequences.Add(node, sequence);

            return sequence;
        }

        internal EvaluationSequence<C> GetSequence(IExecutionNode<C> node)
        {
            evaluationSequences.TryGetValue(node, out var sequence);
            return sequence;
        }

        internal bool IsLocalNode(IExecutionNode<C> node) => localNodes.ContainsKey(node);
        internal int GetLocalValueMapping(IOutput output) => localValueMapping[output];
        internal LocalNodeData GetStaticNodeMapping(IExecutionNode<C> node) => localNodes[node];

        internal void MapSequence(IOperation alias, IOperation existing)
        {
            operationSequences[alias] = operationSequences[existing];
        }

        internal void SetNullSequence(IOperation alias)
        {
            operationSequences[alias] = null;
        }

        // This is used to optimize actions that do not perform any evaluations, so it doesn't have to reset
        // them every single time
        public bool IsEvaluationDirty(ExecutionContext context)
        {
            if (_evaluationFlagsSize == 0)
                return false;

            var flags = context.Values.Read<int>(_localValueStackSize);

            return (flags & 1) != 0;
        }

        public void MarkEvaluationDirty(ExecutionContext context)
        {
            if (_evaluationFlagsSize == 0)
                return;

            ref var flags = ref context.Values.Access<int>(_localValueStackSize);

            flags |= 1;
        }

        /// <summary>
        /// This can be used to explicitly clear the evaluated flags from the outside.
        /// This is necessary in case a node re-evaluates its inputs multiple times (like While or AsyncWhile).
        /// Otherwise the input might be dirty before re-evaluation without ever being actually evaluated again.
        /// </summary>
        public void ClearEvaluationCache(ExecutionContext context)
        {
            if (IsEvaluationDirty((C)context))
                ClearEvaluatedFlags((C)context);
        }

        public bool IsEvaluated(IExecutionNode<C> node, ExecutionContext context)
        {
            GetEvaluationIndex(node, out var pos, out var bitIndex);

            var flags = context.Values.Read<int>(pos);

            return (flags & (1 << bitIndex)) != 0;
        }

        public void MarkEvaluated(IExecutionNode<C> node, ExecutionContext context)
        {
            GetEvaluationIndex(node, out var pos, out var bitIndex);

            ref var flags = ref context.Values.Access<int>(pos);

            flags |= (1 << bitIndex);
        }

        public void EnsureEvaluated(IOutput output, C context)
        {
            if (output.OwnerNode is DataImportNode)
                return;

            var sequence = evaluationSequences[(IExecutionNode<C>)output.OwnerNode];

            if (!sequence.IsLocal)
                throw new InvalidOperationException("Cannot ensure evaluated output on sequences that aren't local");

            sequence.Evaluate(context);
        }

        public void GetEvaluationIndex(IExecutionNode<C> node, out int pos, out int bitIndex)
        {
            var index = localNodes[node].index;

            var intIndex = index / 32;
            bitIndex = index % 32;

            pos = _localValueStackSize + intIndex * 4;
        }

        public void ExecuteImpulseImport(int index, C context)
        {
            if (IsImpulseImportAsync(index))
                throw new InvalidOperationException($"Impulse import {index} is async, cannot execute synchronously!");

            ExecuteSequence((ISyncOperation)GetImpulseImport(index), context);
        }

        public Task ExecuteAsyncImpulseImport(int index, C context)
        {
            if (!IsImpulseImportAsync(index))
                throw new InvalidOperationException($"Impulse import {index} is sync, cannot execute asynchronously!");

            return ExecuteAsyncSequence(GetImpulseImport(index), context);
        }

        public void ExecuteSequence(ISyncOperation operation, C context)
        {
            context.PinFrame();

            IOperation next = operation;

            try
            {
                do
                {
                    if (context.AbortExecution)
                        throw new ExecutionAbortedException(this, operation, next, false);

                    next = operationSequences[next]?.ExecuteSync(context);

                } while (next != null);
            }
            catch(KeyNotFoundException ex)
            {
                throw new Exception($"Sequence is not built for next operation: {next}\nOn Group: {Group}\nStarting operation: {operation}");
            }

            context.UnpinFrame();
        }

        public async Task ExecuteAsyncSequence(IOperation operation, C context)
        {
            context.PinFrame();

            IOperation next = operation;

            try
            {
                do
                {
                    if (context.AbortExecution)
                        throw new ExecutionAbortedException(this, operation, next, false);

                    var sequence = operationSequences[next];

                    if (sequence == null)
                        break;

                    if (sequence.IsAsync)
                        next = await sequence.ExecuteAsync(context);
                    else
                        next = sequence.ExecuteSync(context);

                } while (next != null);
            }
            catch(KeyNotFoundException ex)
            {
                throw new Exception($"Sequence is not built for next operation: {next}");
            }

            context.UnpinFrame();
        }

        public void ExecuteResumption(SyncResumption resumption, C context)
        {
            context.EnterExecution();

            // Since this method is called from the top, we step into the first frame and recursively step deeper and deeper until we're at the last frame
            context.StepIntoFrame(0);

            if (context.CurrentRuntime != this)
                throw new InvalidOperationException("Runtime mistmach! The first frame of the context doesn't match the runtime the resumption is called on.");

            ResumeExecution(resumption, context);

            // We're done with the resumption, we can now exit the final stack frame
            EndStackFrame(context);

            context.ExitExecution();
        }

        public async Task ExecuteAsyncResumption(AsyncResumption resumption, C context)
        {
            await context.TryEnterAsyncExecution();

            // Since this method is called from the top, we step into the first frame and recursively step deeper and deeper until we're at the last frame
            context.StepIntoFrame(0);

            if (context.CurrentRuntime != this)
                throw new InvalidOperationException("Runtime mistmach! The first frame of the context doesn't match the runtime the resumption is called on.");

            await ResumeAsyncExecution(resumption, context);

            // We're done with the resumption, we can now exit the final stack frame
            EndStackFrame(context);

            context.ExitExecution();
        }

        internal void ResumeExecution(SyncResumption resumption, C context)
        {
            if (!context.CurrentFrameIsTop)
            {
                // We haven't reached the top frame yet, must step deeper in
                context.StepIntoFrame((ushort)(context.CurrentFrameIndex + 1));

                // Resume the execution recursively. If the target frame is the top one
                // the flow will actually resume at this point
                var next = context.CurrentNestedNode.ResumeExecution(resumption, context);

                // If there was an impulse export, we execute it in this frame before we continue further
                if (next != null)
                    ExecuteSequence((ISyncOperation)next, context);
            }
            else
            {
                // We are in the actual top frame, we can now resume!
                // Note that we run the sequence directly, we do not pin the frame!
                ExecuteSequence(resumption.Target, context);
            }
        }

        internal async Task ResumeAsyncExecution(AsyncResumption resumption, C context)
        {
            if (!context.CurrentFrameIsTop)
            {
                // We haven't reached the top frame yet, must step deeper in
                context.StepIntoFrame((ushort)(context.CurrentFrameIndex + 1));

                // Resume the execution recursively. If the target frame is the top one
                // the flow will actually resume at this point
                var next = await context.CurrentNestedNode.ResumeAsyncExecution(resumption, context);

                // If there was an impulse export, we execute it in this frame before we continue further
                if (next != null)
                    await ExecuteAsyncSequence(next, context);
            }
            else
            {
                // We are in the actual top frame, we can now resume!
                // Note that we run the sequence directly, we do not pin the frame!
                await ExecuteAsyncSequence(resumption.Target, context);
            }
        }

        public void SetValueImport<T>(int index, T value, C context)
            where T : unmanaged
        {
            context.Values.Write<T>(importsMapping[index], value);
        }

        public void SetObjectImport<T>(int index, T value, C context)
        {
            context.Objects.Write<T>(importsMapping[index], value);
        }

        public void SetValueImport<T>(IOutput output, T value, C context)
            where T : unmanaged
        {
            context.Values.Write<T>(GetLocalValueMapping(output), value);
        }

        public void SetObjectImport<T>(IOutput output, T value, C context)
        {
            context.Objects.Write<T>(GetLocalValueMapping(output), value);
        }

        public void BeginStackFrame(C context, IExecutionNestedNode nestedNode = null)
        {
            context.AllocateFrame(this, nestedNode);

            if (_evaluationFlagsSize > 0)
                ClearEvaluatedFlags(context);

            if (_localValueStackSize > 0)
                ClearValueLocals(context);
        }

        public void PinStackFrame(C context) => context.PinFrame();
        public bool ExitStackFrame(C context) => context.UnpinFrame();

        internal void ClearValueLocals(C context)
        {
            context.Values.Clear(0, _localValueStackSize);
        }

        internal void ClearObjectLocals(C context)
        {
            context.Objects.Clear(0, _localObjectStackSize);
        }

        internal void ClearEvaluatedFlags(C context)
        {
            context.Values.Clear(_localValueStackSize, _evaluationFlagsSize);
        }

        public void RunEvaluation(C context)
        {
            if (IsEvaluationDirty(context))
                ClearEvaluatedFlags(context);

            _exportsEvaluationSequence.Evaluate(context);

            MarkEvaluationDirty(context);
        }

        public void EndStackFrame(C context)
        {
            if (context.CurrentRuntime == this)
            {
                // We clear object locals at the frame exit unlike values. This is because if we don't, then they might end up
                // lingering there a while and pinning the objects in the memory, preventing GC from doing its job, while values
                // are fine to be left until the space needs to be used again
                if (_localObjectStackSize > 0)
                    ClearObjectLocals(context);

                context.DeallocateFrame();
            }
            else
                throw new InvalidOperationException("Runtime mismatch, cannot EndStackFrame for another runtime!");
        }

        internal void InvokeImpulseExport(C context, int index)
        {
            context.InvokeImpulseExport(index);
        }

        #region DEBUG

        public int GetOperationSequenceSteps(IOperation operation) => operationSequences[operation].SequenceSteps;

        public string GetEvaluationSequenceDebug(IOutput output) => evaluationSequences[(IExecutionNode<C>)output.OwnerNode].ToDebugString();

        #endregion

        #region RUNNING EVENTS

        public int DoOnEachNode<T>(ExecutionNodeOperation<T, C> action, C context, bool cache = true, HashSet<NodeRuntime> walkedRuntimes = null)
            where T : INode
        {
            if (walkedRuntimes == null)
                walkedRuntimes = new HashSet<NodeRuntime>();

            // It's the root runtime
            if (walkedRuntimes.Count == 0)
                walkedRuntimes.Add(this);

            context.PinFrame();

            int count = 0;

            foreach (var node in GetNodesOfType<T>(cache))
            {
                action(node, context);
                count++;
            }

            // Run the same action on each nested node
            foreach (var nested in GetNestedNodes(cache))
            {
                if (!walkedRuntimes.Add((NodeRuntime)nested.TargetRuntime))
                    continue;

                count += ((NestedNode<C>)nested).DoOnEachNode(action, context, cache, walkedRuntimes);

                walkedRuntimes.Remove((NodeRuntime)nested.TargetRuntime);
            }

            context.UnpinFrame();

            return count;
        }

        public void MapGlobals(IGlobalValue[] globals, C context)
        {
            if (!context.TryEnterRuntimeOnce(this))
                throw new InvalidOperationException("MapGlobals can only be called at the top runtime, but the runtime has already been entered in given context.");

            try
            {
                BeginStackFrame(context);

                MapGlobalsInternal(globals, context);
            }
            finally
            {
                EndStackFrame(context);

                context.ExitRuntimeOnce(this);
            }
        }

        public void UpdateGlobal<T>(Global<T> global, T value, C context)
        {
            if (!context.TryEnterRuntimeOnce(this))
                throw new InvalidOperationException("Runtime has already been entered once. Make sure the context is empty when calling this.");

            BeginStackFrame(context);

            global.ValueChanged(value, context);

            EndStackFrame(context);

            context.ExitRuntimeOnce(this);
        }

        public void UpdateGlobalsToInitialValue(C context)
        {
            if (!context.TryEnterRuntimeOnce(this))
                throw new InvalidOperationException("Runtime has already been entered once. Make sure the context is empty when calling this.");

            BeginStackFrame(context);

            for (int i = 0; i < GlobalsCount; i++)
                GetGlobal(i).UpdateToInitialValue(context);

            EndStackFrame(context);

            context.ExitRuntimeOnce(this);
        }

        public void ResetGlobalsToDefault(C context)
        {
            if (!context.TryEnterRuntimeOnce(this))
                throw new InvalidOperationException("Runtime has already been entered once. Make sure the context is empty when calling this.");

            BeginStackFrame(context);

            for (int i = 0; i < GlobalsCount; i++)
                GetGlobal(i).ResetValueToDefault(context);

            EndStackFrame(context);

            context.ExitRuntimeOnce(this);
        }

        internal void MapGlobalsInternal(IGlobalValue[] globals, C context)
        {
            if (globals == null)
                throw new ArgumentNullException(nameof(globals));

            if (globals.Length != GlobalsCount)
                throw new ArgumentException("Globals array length must match the number of globals");

            // Map the globals in this scope
            context.CurrentScope.MapGlobals(globals);

            // Go through all the nested nodes and map the globals for them
            foreach (var nestedNode in GetNestedNodes(true))
                ((NestedNode<C>)nestedNode).MapGlobals(globals, context);
        }

        public int RestoreSharedScope(ScopePoint rootScope, C context, byte[] values, object[] objects)
        {
            var nested = rootScope.GetNestedScope(new ScopeKey(this));

            if (nested == null)
                return 0;

            BeginStackFrame(context);

            var count = RestoreSharedScopeInternal(nested, context, values, objects);

            EndStackFrame(context);

            return count;
        }

        int RestoreSharedScopeInternal(ScopePoint point, C context, byte[] values, object[] objects)
        {
            int restoredCount = 0;

            if (ValueStoreSize > 0 || ObjectStoreSize > 0)
            {
                foreach (var node in Nodes)
                {
                    // we can ignore nodes if they have no stores
                    if (node.FixedStoresCount == 0)
                        continue;

                    var offset = point.GetStoredOffset(node);

                    if(offset != null)
                    {
                        bool restored = false;

                        // copy the data
                        if (node.FixedValueStoresSize > 0)
                        {
                            var capturedOffset = point.ValuesStoreOffset + offset.Value.valuesOffset;

                            Array.Copy(values, capturedOffset, context.SharedScope.ValuesStore,
                                context.CurrentScope.ValuesStoreOffset + node.ValueStoreStartOffset,
                                node.FixedValueStoresSize);

                            restored = true;
                        }

                        if(node.FixedObjectStoresSize > 0)
                        {
                            var capturedOffset = point.ObjectsStoreOffset + offset.Value.objectsOffset;

                            Array.Copy(objects, capturedOffset, context.SharedScope.ObjectsStore,
                                context.CurrentScope.ObjectsStoreOffset + node.ObjectStoreStartOffset,
                                node.FixedObjectStoresSize);

                            restored = true;
                        }

                        if (restored)
                            restoredCount++;
                    }
                }
            }

            foreach(var nested in GetNestedNodes(true))
            {
                var nestedScope = point.GetNestedScope(new ScopeKey(nested.TargetRuntime, nested));

                if(nestedScope != null)
                {
                    var nestedNode = (NestedNode<C>)nested;

                    nestedNode.EnterTargetFrame(context);
                    restoredCount += nestedNode.Target.RestoreSharedScopeInternal(nestedScope, context, values, objects);
                    nestedNode.ExitTargetFrame(context);
                }
            }

            return restoredCount;
        }

        #endregion
    }
}
