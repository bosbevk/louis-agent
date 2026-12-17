using LouisAgent.Api.Config.Limits;
using LouisAgent.Api.Contracts.Info;
using LouisAgent.Choices;
using LouisAgent.Core.Agent.Toolsets;
using LouisAgent.Core.Config;
using LouisAgent.Core.Config.Models;
using LouisAgent.Core.Hosting;
using LouisAgent.Core.Prompting;

namespace LouisAgent.Api.Endpoints.Info;

/// <summary>
/// Builds the instance's own replies from what it was built with: its model, its pairs, its roles, and its toolsets.
/// </summary>
/// <remarks>
/// Replace Constructor with Factory Function (Fowler), as C# 14 static extension members, for the reason the admin
/// replies give: the records live in the contract, which can't see the engine factory, a toolset, the LLM settings or
/// the API's limits, so each <c>Of</c> lives here and still reads as <c>Record.Of</c>.
/// </remarks>
/// <seealso href="https://github.com/bosbevk/louis-agent/blob/main/src/docs/adr/0045-typed-answers-and-a-shared-contract.md">ADR 0045: typed answers and a shared contract</seealso>
internal static class InfoReplyFactories
{
    /// <summary>The model reply names the provider and the model from the LLM settings.</summary>
    extension(ModelReply)
    {
        /// <summary>The model this instance answers with.</summary>
        public static ModelReply Of(LlmOptions llm) => new(llm.Provider, llm.Model);
    }

    /// <summary>The roles reply lists each level's enabled roles beside the default voice.</summary>
    extension(RolesReply)
    {
        /// <summary>The roles a session here can choose, per level.</summary>
        public static RolesReply Of(AgentEngineFactory engines) => new(
            engines.DefaultVoice ?? "",
            engines.AvailableRoles(RoleLevel.Agent),
            engines.AvailableRoles(RoleLevel.Subagent),
            engines.AvailableRoles(RoleLevel.Lookup));
    }

    /// <summary>The profiles reply lists the host's pairs.</summary>
    extension(LlmProfilesReply)
    {
        /// <summary>Every pair a session here may open on, the host's own marked.</summary>
        public static LlmProfilesReply Of(ModelPairs pairs) =>
            new([.. pairs.All.Select(pair => ModelPairRow.Of(pair, pairs))]);
    }

    /// <summary>A pair's row says its two words and whether it is the host's own.</summary>
    extension(ModelPairRow)
    {
        /// <summary>One of the host's pairs, as a client reads it.</summary>
        public static ModelPairRow Of(ModelPair pair, ModelPairs pairs) =>
            new(pair.Model, pair.Effort.Wire(), pair == pairs.Default);
    }

    /// <summary>The limits reply carries the sizes a client checks, from the limits the API enforces.</summary>
    extension(LimitsReply)
    {
        /// <summary>The sizes this instance holds a file, a chat's files and an upload to.</summary>
        public static LimitsReply Of(ApiLimits limits) =>
            new(limits.FileBytes, limits.ChatFileBytes, limits.UploadBytes);
    }

    /// <summary>A toolset's row says whether it can load here, from the settings it lacks and what it says itself.</summary>
    extension(ToolsetRow)
    {
        /// <summary>One toolset as a session sees it before it chooses.</summary>
        public static ToolsetRow Of(ToolsetDefinition toolset, ToolsetContext context)
        {
            var status = toolset.Status(context);
            return new ToolsetRow(toolset.Name, toolset.Description, status.IsAvailable, status.Missing,
                status.Reason?.Words);
        }
    }
}
