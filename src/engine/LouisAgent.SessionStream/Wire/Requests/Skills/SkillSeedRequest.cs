namespace LouisAgent.SessionStream.Wire.Requests.Skills;

/// <summary>
/// An upgrade of the skills folder to the seed's version, named so it is never applied by mistake: a version the seed
/// isn't is refused.
/// </summary>
/// <param name="Version">The version the seed's <c>.seed</c> file holds.</param>
public sealed record SkillSeedRequest(int Version);
