using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EnumsNET;

namespace ProtoFlux.Core
{
    [Flags]
    public enum OperationInvokeSource
    {
        SyncImport = 1,
        AsyncImport = 2,
        Continuation = 4,
        SyncCall = 8,
        AsyncCall = 16,
        SyncResumption = 32,
        AsyncResumption = 64,

        NONE = 0,
        ALL_Imports = SyncImport | AsyncImport,
        ALL_Calls = SyncCall | AsyncCall,
        ALL_Sync = SyncCall | SyncImport | SyncResumption,
        ALL_Async = AsyncCall | AsyncImport | AsyncResumption,
        ALL_Resumptions = SyncResumption | AsyncResumption,
        ALL = ALL_Imports | ALL_Calls | ALL_Resumptions | Continuation,
    }

    public struct ImpulseFlowContext
    {
        public bool isAsync;
        public bool isContinuation;
        public HashSet<IOperation> allWalkedOperations;
        public HashSet<IOperation> continuationLoopOperations;

        public void ClearContinuation()
        {
            isContinuation = false;
            continuationLoopOperations = new HashSet<IOperation>();
        }
    }

    public readonly struct ImpulseSource : IEquatable<ImpulseSource>
    {
        public readonly INode node;
        public readonly int impulseIndex;

        public ImpulseSource(INode node, int impulseIndex)
        {
            this.node = node;
            this.impulseIndex = impulseIndex;
        }

        public bool Equals(ImpulseSource other) => this.node == other.node && this.impulseIndex == other.impulseIndex;

        public override int GetHashCode() => HashCode.Combine(node, impulseIndex);

        public override string ToString() => $"{node.GetImpulseName(impulseIndex)} on {node}";
    }

    public abstract class ImpulseValidationError
    {
        public abstract string Description { get; }

        public override string ToString() => Description;
    }

    public class InvalidImpulseTargetError : ImpulseValidationError
    {
        public readonly INode SourceNode;
        public readonly int ImpulseIndex;
        public readonly IOperation TargetOperation;
        public readonly string Reason;

        public InvalidImpulseTargetError(INode sourceNode, int impulseIndex, IOperation targetOperation, string reason)
        {
            this.SourceNode = sourceNode;
            this.ImpulseIndex = impulseIndex;
            this.TargetOperation = targetOperation;
            this.Reason = reason;
        }

        public override string Description => $"InvalidTarget for Impulse {SourceNode.GetImpulseName(ImpulseIndex)} on {SourceNode}. Targetting: {TargetOperation}. Reason: {Reason}";
    }

    public class ImpulseLoopError : ImpulseValidationError
    {
        public readonly INode Node;
        public readonly int ImpulseIndex;
        public readonly bool IsAsync;

        public ImpulseLoopError(INode node, int impulseIndex, bool isAsync)
        {
            this.Node = node;
            this.ImpulseIndex = impulseIndex;
            this.IsAsync = isAsync;
        }

        public override string Description => $"Continuation Loop detected at impulse {Node.GetImpulseName(ImpulseIndex)} on node {Node}";
    }

    public class ImpulseFlowError : ImpulseValidationError
    {
        public IOperation Origin { get; private set; }
        public bool OriginIsAsync { get; private set; }
        public bool OriginIsContinuation { get; private set; }

        public readonly INode ReferencingNode;
        public readonly int ImpulseIndex;
        public readonly IOperation Target;

        public readonly bool ContextIsAsync;
        public readonly bool ContextIsContinuation;

        public readonly string Reason;

        public void SetOriginInfo(IOperation origin, bool originIsAsync, bool originIsContinuation)
        {
            Origin = origin;

            OriginIsAsync = originIsAsync;
            OriginIsContinuation = originIsContinuation;
        }

        public ImpulseFlowError(INode referencingNode, int impulseIndex, IOperation target,
            ImpulseFlowContext context, string reason) : this(referencingNode, impulseIndex, target, context.isAsync, context.isContinuation, reason)
        {

        }

        public ImpulseFlowError(INode referencingNode, int impulseIndex, IOperation target,
            bool contextIsAsync, bool contextIsContinuation,
            string reason)
        {
            ReferencingNode = referencingNode;
            ImpulseIndex = impulseIndex;
            Target = target;

            ContextIsAsync = contextIsAsync;
            ContextIsContinuation = contextIsContinuation;

            Reason = reason;
        }

        public override string Description => $"InvalidImpulseFlow originating from {Origin} (Async: {OriginIsAsync}, Continuation: {OriginIsContinuation}). " +
            $"Impulse {ReferencingNode.GetImpulseName(ImpulseIndex)} (Async: {ContextIsAsync}, Continuation: {ContextIsContinuation}) on {ReferencingNode} is targetting: {Target}: {Reason}";
    }

    public static class ImpulseValidator
    {
        /// <summary>
        /// Validates if given target is a valid direct target of given impulse.
        /// This doesn't do any deeper checking, only checkes if the target can be directly referenced.
        /// If this function returns true, the target can still be invalid - for example by forming an infinite loop
        /// </summary>
        /// <param name="node"></param>
        /// <param name="impulseIndex"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public static InvalidImpulseTargetError ValidateTarget(this INode node, int impulseIndex, IOperation target)
        {
            // cross runtime impulses aren't supported right now
            // in case they're added in the future though, we can provide support for them here
            if (node.Runtime != target.OwnerNode.Runtime)
                return new InvalidImpulseTargetError(node, impulseIndex, target, "Runtime mismatch");

            var type = node.GetImpulseType(impulseIndex);

            // Sync calls and resumptions cannot impulse async operations
            if (target is IAsyncOperation && (type == ImpulseType.Call || type == ImpulseType.SyncResumption))
                return new InvalidImpulseTargetError(node, impulseIndex, target, "Cannot target async from sync impulse");

            // Continuation exports can only be targetted by other continuations
            // Note that this doesn't do any deeper checking - everything that leads to this impulse must also be
            // a pure continuation flow - no calls!
            if (target is ContinuationExport && type != ImpulseType.Continuation)
                return new InvalidImpulseTargetError(node, impulseIndex, target, "Cannot target continuation export from a non-continuation");

            return null;
        }

        public static bool CanImpulse(this INode node, string impulseName, IOperation target)
        {
            var metadata = node.Metadata;
            var data = metadata.GetImpulseByName(impulseName);

            return node.CanImpulse(data.Index, target);
        }

        /// <summary>
        /// Checks if given target can be impulsed from given impulse of given node in the current node setup.
        /// This is to be used for any UI as a way to determine if a given connection can be made, before it's actually made.
        /// </summary>
        /// <param name="node">Node that owns the impulse</param>
        /// <param name="impulseIndex">Index of given impulse on the node</param>
        /// <param name="target">The target that this impulse would be set to.</param>
        /// <returns>Whether the given target can be impulse target</returns>
        public static bool CanImpulse(this INode node, int impulseIndex, IOperation target)
        {
            if (node.ValidateTarget(impulseIndex, target) != null)
                return false;

            // continuations cannot form any loops - other impulses are ok (those will be dynamically checked and
            // broken during execution if they end up forming infinite loops
            if (node.WouldFormContinuationLoop(impulseIndex, target))
                return false;

            if (target.ReachesAsyncOperation())
            {
                // This target reaches an async operation. This means that this target will only be valid if the node
                // is actually being called from async context
                var sources = node.ComputeOperationInvokeSourcesForImpulse(impulseIndex);

                // It's being invoked from sync call or import, meaning it's not a valid target
                if (sources.HasAnyFlags(OperationInvokeSource.ALL_Sync))
                    return false;
            }

            if (target is ContinuationExport)
            {
                // Continuation exports must be reached purely from continuations, never any calls!
                var sources = node.ComputeOperationInvokeSourcesForImpulse(impulseIndex);

                if (sources.HasAnyFlags(OperationInvokeSource.ALL_Calls))
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Determines if given impulse targetting specific target would form an infinite continuation loop
        /// </summary>
        /// <param name="node"></param>
        /// <param name="impulseIndex"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public static bool WouldFormContinuationLoop(this INode node, int impulseIndex, IOperation target)
        {
            // It's not a continuation - continuation loop can't be formed
            if (node.GetImpulseType(impulseIndex) != ImpulseType.Continuation)
                return false;

            var context = new ImpulseFlowContext();

            context.isAsync = true;
            context.isContinuation = true;
            context.allWalkedOperations = new HashSet<IOperation>();
            context.continuationLoopOperations = new HashSet<IOperation>();

            context.continuationLoopOperations.Add(target);

            return target.ValidateImpulseFlow(context) != null;
        }

        public static OperationInvokeSource ComputeOperationInvokeSourcesForImpulse(this INode node, int impulseIndex)
        {
            // Compute sources for the node itself
            var sources = node.ComputeNodeOperationInvokeSources();

            // Include the source of the referenced impulse
            switch (node.GetImpulseType(impulseIndex))
            {
                case ImpulseType.Call:
                    sources |= OperationInvokeSource.SyncCall;
                    break;

                case ImpulseType.AsyncCall:
                    sources |= OperationInvokeSource.AsyncCall;
                    break;

                case ImpulseType.SyncResumption:
                    sources |= OperationInvokeSource.SyncResumption;
                    break;

                case ImpulseType.AsyncResumption:
                    sources |= OperationInvokeSource.AsyncResumption;
                    break;
            }

            return sources;
        }

        /// <summary>
        /// This determines the sources in which the operations on given node are invoked
        /// </summary>
        /// <param name="node"></param>
        /// <returns></returns>
        public static OperationInvokeSource ComputeNodeOperationInvokeSources(this INode node)
        {
            var runtime = node.Runtime;

            var sources = OperationInvokeSource.NONE;

            for (int i = 0; i < runtime.ImpulseImportsCount; i++)
                sources |= ComputeOperationInvokeSourcesFromImpulseImport(runtime, i, node);

            return sources;
        }

        /// <summary>
        /// Determines the sources in which given target node is reached from this particular impulse import (if any at all)
        /// </summary>
        /// <param name="runtime"></param>
        /// <param name="importIndex"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public static OperationInvokeSource ComputeOperationInvokeSourcesFromImpulseImport(NodeRuntime runtime, int importIndex, INode target)
        {
            var import = runtime.GetImpulseImport(importIndex);

            if (import == null)
                return OperationInvokeSource.NONE;

            OperationInvokeSource sources;

            if (import != target)
            {
                sources = ComputeOperationInvokeSourcesFromSource(import.OwnerNode, target);

                // If it's not being hit at all, just return none
                if (sources == OperationInvokeSource.NONE)
                    return OperationInvokeSource.NONE;
            }
            else
                sources = OperationInvokeSource.NONE;

            // It's hit from this impulse, flag the type of impulse this is
            sources |= runtime.IsImpulseImportAsync(importIndex) ? OperationInvokeSource.AsyncImport : OperationInvokeSource.SyncImport;

            return sources;
        }

        /// <summary>
        /// Determines the sources in which given target node is invoked from given source node (if any at all)
        /// </summary>
        /// <param name="node"></param>
        /// <param name="target"></param>
        /// <returns></returns>
        public static OperationInvokeSource ComputeOperationInvokeSourcesFromSource(this INode node, INode target)
        {
            var sources = OperationInvokeSource.NONE;

            for (int i = 0; i < node.ImpulseCount; i++)
            {
                var impulseTarget = node.GetImpulseTarget(i);

                if (impulseTarget == null)
                    continue;

                // The node was hit. Update the flags
                if (impulseTarget.OwnerNode == target)
                {
                    switch (node.GetImpulseType(i))
                    {
                        case ImpulseType.Continuation:
                            sources |= OperationInvokeSource.Continuation;
                            break;

                        case ImpulseType.Call:
                            sources |= OperationInvokeSource.SyncCall;
                            break;

                        case ImpulseType.AsyncCall:
                            sources |= OperationInvokeSource.AsyncCall;
                            break;

                        case ImpulseType.SyncResumption:
                            sources |= OperationInvokeSource.SyncResumption;
                            break;

                        case ImpulseType.AsyncResumption:
                            sources |= OperationInvokeSource.AsyncResumption;
                            break;
                    }

                    // It's being called from all, no point in searching further
                    if (sources == OperationInvokeSource.ALL)
                        return sources;
                }
                else
                {
                    // search recursively and add the results 
                    sources |= ComputeOperationInvokeSourcesFromSource(impulseTarget.OwnerNode, target);
                }
            }

            return sources;
        }

        /// <summary>
        /// Determines if given operation and any potential operations it invokes further down the chain are async
        /// </summary>
        /// <param name="operation">Operation to start the search from</param>
        /// <returns></returns>
        public static bool ReachesAsyncOperation(this IOperation operation)
        {
            if (operation == null)
                return false;

            // We have reached the async operation!
            if (operation is IAsyncOperation)
                return true;

            var node = operation.OwnerNode;

            for (int i = 0; i < node.ImpulseCount; i++)
            {
                // If it's a synchronous call, we know for sure that it won't reach asynchronous operation 
                // (assuming that all connections prior to this have been validated)
                if (node.GetImpulseType(i) == ImpulseType.Call)
                    continue;

                // We can ignore async calls here, because we're sure that they won't be called at this point
                // We checked earlier that the operation that's being targetted is not an async operation,
                // meaning that whatever it does - it can't call any of the async impulses (unless it does something nasty,
                // but we don't care about that)
                if (node.GetImpulseType(i) == ImpulseType.AsyncCall)
                    continue;

                var target = node.GetImpulseTarget(i);

                if (target == null)
                    continue;

                if (target.ReachesAsyncOperation())
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Determines if impulse flow is valid for given node in given context. This determines if there are any 
        /// illegal flow references - e.g. trying to continue to an async operation from sync context or
        /// doing a continuation export from a call.
        /// </summary>
        /// <param name="node">Those node from which to search from</param>
        /// <param name="isAsync">Whether this node is called from async context</param>
        /// <param name="isContinuation">Whther this node is called from a continuation</param>
        /// <returns></returns>
        public static ImpulseValidationError ValidateImpulseFlow(this IOperation targettedOperation, ImpulseFlowContext context)
        {
            var node = targettedOperation.OwnerNode;

            // Check first, in case the targetting is directly from impulse import and do not validate the node further
            if (targettedOperation is ContinuationExport)
            {
                if (context.isContinuation)
                    return null;

                return new ImpulseFlowError(node, -1, targettedOperation, context, "Non-continuations cannot target continuation exports.");
            }

            if (targettedOperation is CallExport)
                return null;

            if(targettedOperation is AsyncCallExport)
            {
                if (context.isAsync)
                    return null;

                return new ImpulseFlowError(node, -1, targettedOperation, context, "Non-async flow cannot target async call export");
            }

            targettedOperation.FindOperationIndex(out int targettedOperationIndex, out int targettedListIndex);

            for (int i = 0; i < node.ImpulseCount; i++)
            {
                var impulseName = node.GetImpulseName(i);

                var target = node.GetImpulseTarget(i);

                if (target == null)
                    continue;

                // Skip impulses that will never be continued to from the targetted operation
                if (targettedListIndex < 0)
                {
                    if (!node.CanOperationContinueTo(targettedOperationIndex, impulseName))
                        continue;
                }
                else
                {
                    if (!node.CanOperationListContinueTo(targettedListIndex, impulseName))
                        continue;
                }

                ImpulseFlowError GenerateError(string reason) => new ImpulseFlowError(node, i, target, context, reason);

                bool isAlreadyWalked = !context.allWalkedOperations.Add(target);
                bool continuationTracked = true;

                try
                {
                    var type = node.GetImpulseType(i);

                    // We reached a continuation export, but we're in a continuation, This is invalid!
                    if (target is ContinuationExport && !context.isContinuation)
                        return GenerateError("Non-continuations cannot target continuation exports.");

                    // We reached an async operation, but we're not in async context! This is also invalid, unless it's a resumption
                    // Async resumptions can switch the flow from sync to asynchronous, because they're not executed directly
                    if (target is IAsyncOperation && !context.isAsync && type != ImpulseType.AsyncResumption)
                        return GenerateError("Cannot target async operations from synchronous context");

                    var nextContext = context;

                    // If the impulse is not a continuation, we are now within an explicit call context, must clear the flag
                    if (type != ImpulseType.Continuation)
                    {
                        nextContext.ClearContinuation();
                        continuationTracked = false;
                    }

                    // This is checked specifically after clearing continuations, because if this is a call that would form a loop
                    // We need to start the list fresh, because non-continuations break up the loops
                    if (!nextContext.continuationLoopOperations.Add(target))
                        return new ImpulseLoopError(node, i, context.isAsync);

                    if (nextContext.isAsync)
                    {
                        // If the impulse is a sync call, we need to clear the async status
                        if (type == ImpulseType.Call || type == ImpulseType.SyncResumption)
                            nextContext.isAsync = false;
                    }
                    else
                    {
                        // Async resumption will change the context to async, even if we arrived here in a synchronous one
                        if (type == ImpulseType.AsyncResumption)
                            nextContext.isAsync = true;
                    }

                    // Test recursively, but only if it hasn't been walked yet
                    if (!isAlreadyWalked)
                    {
                        var result = ValidateImpulseFlow(target, nextContext);

                        if (result != null)
                            return result;
                    }
                }
                finally
                {
                    if (!isAlreadyWalked)
                        context.allWalkedOperations.Remove(target);

                    if(continuationTracked)
                        context.continuationLoopOperations.Remove(target);
                }
            }

            return null;
        }

        public static void GetSourcesUnreachableFromImports(this NodeRuntime runtime, HashSet<ImpulseSource> sources)
        {
            if (sources.Count > 0)
                throw new ArgumentException("Hash set must be empty!");

            // fill it will all the nodes that have calls first
            for (int i = 0; i < runtime.NodeCount; i++)
            {
                var node = runtime.GetNodeGeneric(i);

                // Can skip any nodes that have no impulses at all
                if (node.FixedImpulseCount == 0 && node.DynamicImpulseCount == 0)
                    continue;

                for (int n = 0; n < node.ImpulseCount; n++)
                {
                    var target = node.GetImpulseTarget(n);

                    if (target != null && !(target is ImpulseExport))
                        sources.Add(new ImpulseSource(node, n));
                }
            }

            for (int i = 0; i < runtime.ImpulseImportsCount; i++)
            {
                var target = runtime.GetImpulseImport(i);

                if (target == null)
                    continue;

                // We must add a dummy key, otherwise the recursive removal will think that it's already been reached
                RemoveReachableSources(target, sources);
            }
        }

        static void RemoveReachableSources(IOperation operation, HashSet<ImpulseSource> sources, HashSet<Node> walkedNodes = null)
        {
            // No more sources are left, we can stop the search
            if (sources.Count == 0)
                return;

            var node = operation.OwnerNode;

            if (node.FixedImpulseCount == 0 && node.DynamicImpulseCount == 0)
                return;

            var operationIndex = operation.FindLinearOperationIndex();

            for(int i = 0; i < node.FixedImpulseCount; i++)
            {
                if (!node.CanOperationContinueTo(operationIndex, node.GetImpulseName(i)))
                    continue;

                var target = node.GetImpulseTarget(i);

                if (target == null)
                    continue;

                var impulse = new ImpulseSource(node, i);

                // If the source is not in the list, we don't need to follow up the impulse flow
                if (!sources.Remove(impulse))
                    continue;

                walkedNodes?.Add(target.OwnerNode);

                RemoveReachableSources(target, sources, walkedNodes);
            }

            int impulseOffset = node.FixedImpulseCount;

            for(int i = 0; i < node.DynamicImpulseCount; i++)
            {
                var list = node.GetImpulseList(i);

                if (!node.CanOperationContinueTo(operationIndex, node.GetImpulseListName(i)))
                {
                    impulseOffset += list.Count;
                    continue;
                }                

                for(int n = 0; n < list.Count; n++)
                {
                    var target = list.GetImpulseTarget(n);

                    if (target == null)
                        continue;

                    var impulse = new ImpulseSource(node, impulseOffset + n);

                    if (!sources.Remove(impulse))
                        continue;

                    walkedNodes?.Add(target.OwnerNode);

                    RemoveReachableSources(target, sources, walkedNodes);
                }

                impulseOffset += list.Count;
            }
        }

        /// <summary>
        /// Determines if all impulse connections within all runtimes of a given node group are valid
        /// </summary>
        /// <param name="group"></param>
        /// <returns></returns>
        public static ImpulseValidationError ValidateImpulseConnections(this NodeGroup group)
        {
            foreach (var runtime in group.Runtimes)
            {
                var result = runtime.ValidateImpulseConnections();

                if (result != null)
                    return result;
            }

            return null;
        }

        /// <summary>
        /// Determines if all impulse connections within a given node runtime are valid and the runtime can be built and executed.
        /// </summary>
        /// <param name="runtime"></param>
        /// <returns></returns>
        public static ImpulseValidationError ValidateImpulseConnections(this NodeRuntime runtime)
        {
            // Check if there are any invalid sources
            for (int i = 0; i < runtime.NodeCount; i++)
            {
                var node = runtime.GetNodeGeneric(i);

                for (int j = 0; j < node.ImpulseCount; j++)
                {
                    var target = node.GetImpulseTarget(j);

                    if (target == null)
                        continue;

                    var error = node.ValidateTarget(j, target);

                    if (error != null)
                        return error;
                }
            }

            // Determine if all impulse flows are valid
            for (int i = 0; i < runtime.ImpulseImportsCount; i++)
            {
                var target = runtime.GetImpulseImport(i);

                if (target == null)
                    continue;

                var isAsync = runtime.IsImpulseImportAsync(i);

                var context = new ImpulseFlowContext();

                context.isContinuation = true;
                context.isAsync = isAsync;
                context.allWalkedOperations = new HashSet<IOperation>();
                context.continuationLoopOperations = new HashSet<IOperation>();

                context.continuationLoopOperations.Add(target);

                var result = target.ValidateImpulseFlow(context);

                if (result is ImpulseFlowError flowError)
                    flowError.SetOriginInfo(target, isAsync, true);

                if (result != null)
                    return result;
            }

            // Validate remainder nodes that have calls, but are not reachable from imports
            var unreachableSources = new HashSet<ImpulseSource>();
            runtime.GetSourcesUnreachableFromImports(unreachableSources);

            foreach (var source in unreachableSources)
            {
                var type = source.node.GetImpulseType(source.impulseIndex);
                var target = source.node.GetImpulseTarget(source.impulseIndex);

                var isAsync = type == ImpulseType.AsyncCall || type == ImpulseType.AsyncResumption;

                var context = new ImpulseFlowContext();

                context.isContinuation = type == ImpulseType.Continuation;
                // Continuations are assumed to be triggered as async to avoid false positives.
                context.isAsync = isAsync || context.isContinuation;
                context.allWalkedOperations = new HashSet<IOperation>();
                context.continuationLoopOperations = new HashSet<IOperation>();

                context.continuationLoopOperations.Add(target);

                var result = target.ValidateImpulseFlow(context);

                if (result is ImpulseFlowError flowError)
                    flowError.SetOriginInfo(target, isAsync, true);

                if(result != null)
                    return result;
            }

            return null;
        } 
    }
}
