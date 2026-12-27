using Microsoft.Extensions.Configuration;

namespace LouisAgent.Site.Tests.Deploy;

/// <summary>
/// Holds what makes and releases the framework's two sites: the deploy script beside their yaml and the framework's
/// own Bicep file, which knows both apps and offers only the verbs that make and release them, and each app's yaml,
/// which names what is its own and what it shares. The old VM stays with Puls, and Puls's tests hold it.
/// </summary>
/// <remarks>Plain string checks on the files' lines, no regex (ADR 0057).</remarks>
public class DeployFilesTests
{
    /// <summary>The deploy script, one for both apps, beside their yaml: every verb takes -App.</summary>
    private static readonly string Script = File.ReadAllText(
        Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/deploy.ps1"));

    /// <summary>The functions behind the script's images verb, in a file of their own beside it.</summary>
    private static readonly string ImagesScript = File.ReadAllText(
        Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/images.ps1"));

    /// <summary>louis-agent.dev's yaml, in src/site with the site, with what's its own.</summary>
    private static readonly string[] CodingApp = File.ReadAllLines(
        Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/louis-agent-app.yaml"));

    /// <summary>
    /// The script knows its two apps: louis-agent.dev, with its image, Dockerfile, yaml and host, and the framework's
    /// site.
    /// </summary>
    [TestCase("[ValidateSet('louis-agent-app', 'louis-agent-framework-app')]")]
    [TestCase("Image = 'louis-agent-site'")]
    [TestCase("Dockerfile = 'src\\site\\docker\\Dockerfile'")]
    [TestCase("Yaml = 'src\\site\\deploy\\azure\\louis-agent-app.yaml'")]
    [TestCase("louis-agent.dev")]
    public void TheScript_KnowsBothApps(string text) => Assert.That(Script, Does.Contain(text));

    /// <summary>
    /// Each site runs as one copy: the budgets' running total lives in one process's memory, so a second copy would
    /// count and approve on its own. The line beside it says why, and when a second copy may come.
    /// </summary>
    [TestCase("src/site/deploy/azure/louis-agent-app.yaml")]
    [TestCase("src/site/deploy/azure/louis-agent-framework-app.yaml")]
    public void EachSite_RunsOneCopy_ForTheBudgets(string app)
    {
        var lines = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, app));

        int oneCopy = Array.FindIndex(lines, line => line.Trim() == "maxReplicas: 1");

        Assert.That(oneCopy, Is.GreaterThan(1), "one copy");
        Assert.That($"{lines[oneCopy - 2]} {lines[oneCopy - 1]}",
            Does.Contain("budgets").And.Contain("shared between copies"));
    }

    /// <summary>
    /// update writes the filled yaml with no byte-order mark: Windows PowerShell 5.1's Set-Content -Encoding
    /// utf8 always writes one, and with it in front az's yaml reader takes the first comment for a key and refuses
    /// the file. PowerShell 7, on the release runner, writes none, so only a run on Windows showed it.
    /// </summary>
    [Test]
    public void TheUpdate_WritesTheYaml_WithNoByteOrderMark()
    {
        const string withNoMark =
            "[System.IO.File]::WriteAllText($resolved, $filled, [System.Text.UTF8Encoding]::new($false))";

        Assert.That(Script, Does.Contain(withNoMark).And.Not.Contain("Set-Content $resolved"));
    }

    /// <summary>
    /// build makes the image with Docker where the script runs, a person's PC or the release's runner, signs in to the
    /// registry and pushes it. Building in the registry (<c>az acr build</c>) ran on Azure's own machines on the
    /// clock, about R850 a month at a few merges a day, where the runner builds for nothing.
    /// </summary>
    [Test]
    public void TheBuild_IsDockerWhereTheScriptRuns_ThenAPush() =>
        Assert.That(Script, Does.Contain("acr login -n $Registry").And.Contain("Invoke-Docker build")
            .And.Contain("Invoke-Docker push").And.Not.Contain("acr build"));

    /// <summary>
    /// The apps and their environment have a group of their own, on no network, and every command on an app or
    /// on the environment's certificates goes there; the shared parts stay in the first group.
    /// </summary>
    [Test]
    public void EveryAppCommand_GoesToTheAppsGroup()
    {
        var lines = Script.Split('\n').Concat(ImagesScript.Split('\n'));
        var appCommands = lines.Where(line => line.Contains("containerapp ", StringComparison.Ordinal) &&
                                              line.Contains(" -g ", StringComparison.Ordinal)).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(Script, Does.Contain("$AppsGroup = 'rg-louis-agent-za'")
                .And.Contain("$Environment = 'louis-agent-env'"));
            Assert.That(appCommands, Is.Not.Empty);
            Assert.That(appCommands, Is.All.Contains("-g $AppsGroup"));
        });
    }

    /// <summary>
    /// What takes an image out of the registry stands once in the two files, in the function that checks it first, and
    /// can take one manifest alone. No line uses a command that could take a whole repository or a tag.
    /// </summary>
    [Test]
    public void TheCommandThatDeletesAnImage_StandsOnce()
    {
        const string deletes = "Invoke-Az acr manifest delete -r $Registry -n \"${Repository}@$Digest\" --yes";
        string[] never = ["acr repository delete", "acr repository untag", "acr purge", "acr run", "acr rest"];
        var lines = Script.Split('\n').Concat(ImagesScript.Split('\n')).Select(line => line.Trim()).ToList();
        int function = ImagesScript.IndexOf("function Remove-Manifest(", StringComparison.Ordinal);

        Assert.That(function, Is.GreaterThanOrEqualTo(0), "the function that deletes");
        string body = ImagesScript[function..ImagesScript.IndexOf("\n}", function, StringComparison.Ordinal)];
        Assert.Multiple(() =>
        {
            Assert.That(lines.Where(line => line.Contains("manifest delete", StringComparison.OrdinalIgnoreCase)),
                Is.EqualTo(new[] { deletes }));
            Assert.That(body, Does.Contain(deletes));
            foreach (string command in never)
                Assert.That(lines, Has.None.Contains(command).IgnoreCase, command);
        });
    }

    /// <summary>
    /// infra makes the apps' group before it deploys the Bicep, which deploys the environment into it and gives
    /// the release identity its right there.
    /// </summary>
    [Test]
    public void TheInfra_MakesTheAppsGroupFirst()
    {
        int makes = Script.IndexOf("group create -n $AppsGroup", StringComparison.Ordinal);
        int deploys = Script.IndexOf("deployment group create", StringComparison.Ordinal);

        Assert.That(makes, Is.GreaterThan(0).And.LessThan(deploys));
    }

    /// <summary>
    /// The script offers only what makes and releases the two sites: the framework's own Bicep file through infra,
    /// then the verbs that release them and the one that lists their images. The old Bicep build's vm and sql-access,
    /// which would make the VM, Mongo and SQL again, are gone with Puls.
    /// </summary>
    [Test]
    public void TheScript_OffersOnlyTheSitesVerbs()
    {
        const string verbs =
            "'infra', 'build', 'workspace', 'secrets', 'update', 'release', 'domain', 'logs', 'images'";

        Assert.That(Script, Does.Contain($"[ValidateSet({verbs})]")
            .And.Not.Contain("'vm' {").And.Not.Contain("'sql-access' {"));
    }

    /// <summary>
    /// infra shows Azure's what-if of the framework's Bicep file and deploys it only on a yes, under the name the
    /// other verbs read their outputs from: a person deploys it, never CI.
    /// </summary>
    [TestCase("--confirm-with-what-if")]
    [TestCase("-f (Join-Path $PSScriptRoot 'main.bicep') -p (Join-Path $PSScriptRoot 'main.bicepparam')")]
    [TestCase("$Deployment = 'louis-agent-infra'")]
    public void TheInfraVerb_DeploysTheFileOnAYes(string text) => Assert.That(Script, Does.Contain(text));

    /// <summary>Nothing reads the old Bicep build's outputs any more: its file left with Puls.</summary>
    [Test]
    public void TheScript_NoLongerReadsPulssBuild() => Assert.That(Script, Does.Not.Contain("puls-build"));

    /// <summary>
    /// The framework's site's entry in the script's table of apps, from its own line to the brace that closes it.
    /// </summary>
    private static string FrameworkEntry()
    {
        int start = Script.IndexOf("'louis-agent-framework-app' = @{", StringComparison.Ordinal);
        Assert.That(start, Is.GreaterThanOrEqualTo(0), "the table has no entry for louis-agent-framework-app");
        int end = Script.IndexOf("\n    }", start, StringComparison.Ordinal);
        return Script[start..end];
    }

    /// <summary>
    /// The framework's app is built from its own image and yaml, answers at its subdomain, and keeps its own keys in
    /// a store and under a suffix of its own, while it reads the vault with louis-agent.dev's identity and logs to its
    /// share.
    /// </summary>
    [TestCase("Image = 'louis-agent-site-framework'")]
    [TestCase("Dockerfile = 'src\\site\\docker\\Dockerfile.framework'")]
    [TestCase("Yaml = 'src\\site\\deploy\\azure\\louis-agent-framework-app.yaml'")]
    [TestCase("Config = 'src\\site\\config'")]
    [TestCase("SecretsId = 'louis-agent-framework'")]
    [TestCase("IdentityOutput = 'codingAppIdentityId'")]
    [TestCase("Share = 'louis-agent-workspace'")]
    [TestCase("Hostname = 'framework.louis-agent.dev'")]
    [TestCase("Suffix = '-framework'")]
    public void TheFrameworksEntry_NamesWhatIsItsOwn_AndWhatItShares(string text) =>
        Assert.That(FrameworkEntry(), Does.Contain(text));

    /// <summary>
    /// The domain verb tells an apex from a subdomain by its parts: louis-agent.dev has two and takes the
    /// apex's A record; framework.louis-agent.dev has three and takes a CNAME and an asuid TXT at its own first label,
    /// never louis-agent.dev's own A record.
    /// </summary>
    [TestCase("$apex = $Hostname.Split('.').Count -eq 2")]
    [TestCase("$label = $Hostname.Split('.')[0]")]
    [TestCase("Write-Host \"  CNAME  $label")]
    [TestCase("Write-Host \"  TXT    asuid.$label")]
    public void TheDomainVerb_GivesASubdomainItsOwnRecords(string text) => Assert.That(Script, Does.Contain(text));

    /// <summary>The old rule, which took any name but www for an apex, is gone.</summary>
    [Test]
    public void TheDomainVerb_NoLongerTakesEveryNameButWwwForAnApex() =>
        Assert.That(Script, Does.Not.Contain("$Hostname -notmatch '^www\\.'"));

    /// <summary>
    /// The framework's entry names the folders its share must hold before its revision mounts one: framework, then its
    /// logs and its data, a parent before its children.
    /// </summary>
    [Test]
    public void TheFrameworksEntry_NamesTheFoldersItsMountsNeed() =>
        Assert.That(FrameworkEntry(), Does.Contain("Folders = @('framework', 'framework/logs', 'framework/data')"));

    /// <summary>
    /// The framework's app keeps its evals' runs and recordings on the share, in a folder of its own beside its logs.
    /// </summary>
    [TestCase("subPath: framework/data")]
    [TestCase("mountPath: /data")]
    public void TheFrameworksApp_KeepsItsDataOnTheShare(string line) =>
        Assert.That(FrameworkApp(), Does.Contain(line));

    /// <summary>
    /// What the framework's app is told in Azure is in its program's appsettings.Production.json: where its evals'
    /// runs and recordings are kept, its door open to the framework Orbi at 20 a day, and the docs its image carries.
    /// </summary>
    [TestCase("Evals:DataFolder", "/data")]
    [TestCase("Agent:ReplayDirectory", "/data/recordings")]
    [TestCase("Api:Door:Identities:0", "louis-agent-framework")]
    [TestCase("Api:Door:SessionsPerDay", "20")]
    [TestCase("Packs:Docs:Root", "/app/docs")]
    [TestCase("Api:SiteAddress:Address", "https://framework.louis-agent.dev")]
    public void TheFrameworksApp_IsToldItsSettings_InItsProductionFile(string key, string value) =>
        Assert.That(ProductionOf("LouisAgent.SiteFrameworkApi")[key], Is.EqualTo(value));

    /// <summary>
    /// What louis-agent.dev is told in Azure is in its program's appsettings.Production.json: its address, its door,
    /// its clock and its currency, and the docs its image carries.
    /// </summary>
    [TestCase("Api:SiteAddress:Address", "https://louis-agent.dev")]
    [TestCase("Api:Door:Identities:0", "louis-agent-guide")]
    [TestCase("Api:Door:SessionsPerDay", "20")]
    [TestCase("Agent:HostTimeZone", "Africa/Johannesburg")]
    [TestCase("Agent:HostCulture", "en-ZA")]
    [TestCase("Packs:Docs:Root", "/app/docs")]
    public void TheSitesApp_IsToldItsSettings_InItsProductionFile(string key, string value) =>
        Assert.That(ProductionOf("LouisAgent.SiteApi")[key], Is.EqualTo(value));

    /// <summary>A site program's appsettings.Production.json, read as its host reads it in Azure.</summary>
    private static IConfiguration ProductionOf(string program) =>
        new ConfigurationBuilder()
            .AddJsonFile(Path.Combine(TestPaths.RepoRoot, "src/site", program, "appsettings.Production.json"))
            .Build();

    /// <summary>
    /// A release makes the folders its app names on the share before the revision, so a first release finds its logs
    /// folder; the storage key is read only when there are folders to make, so louis-agent.dev's release, which names
    /// none, never reads it.
    /// </summary>
    [TestCase("if ($AppInfo.Folders.Count -gt 0) {")]
    [TestCase("foreach ($folder in $AppInfo.Folders) {")]
    [TestCase("""
              Invoke-Az storage directory create --account-name 'pulsstorage' --account-key $key --share-name $AppInfo.Share -n $folder -o none
              """)]
    public void TheRelease_MakesTheFoldersItsAppNames(string text)
    {
        int release = Script.IndexOf("    'release' {", StringComparison.Ordinal);
        int build = Script.IndexOf("& $PSCommandPath build", release, StringComparison.Ordinal);

        Assert.That(Script[release..build], Does.Contain(text));
    }

    /// <summary>louis-agent.dev's entry names no folders, so its release makes none.</summary>
    [Test]
    public void TheSitesEntry_NamesNoFolders()
    {
        int start = Script.IndexOf("'louis-agent-app' = @{", StringComparison.Ordinal);
        int end = Script.IndexOf("\n    }", start, StringComparison.Ordinal);

        Assert.That(Script[start..end], Does.Contain("Folders = @()"));
    }

    /// <summary>
    /// The secrets each app puts in the vault come from its own user-secrets store, so the two apps' keys can differ;
    /// each is read by the setting's key.
    /// </summary>
    [TestCase("SecretsId = 'louis-agent-site';")]
    [TestCase("SecretsId = 'louis-agent-framework';")]
    [TestCase("return Get-StoreValue $AppInfo.SecretsId $Key")]
    [TestCase("Get-AppSecret 'Llm:Profiles:anthropic:ApiKey'")]
    [TestCase("Get-AppSecret 'Api:ApiKey'")]
    [TestCase("Get-AppSecret 'Api:Admin:Key'")]
    public void EachApp_ReadsItsKeys_FromItsOwnStore(string text) => Assert.That(Script, Does.Contain(text));

    /// <summary>
    /// Both apps keep their chats in the one database: one vault secret holds its address for every app, its
    /// password is the cluster's one, read from the site's store whichever app is released, and no app's entry names
    /// a chats secret of its own.
    /// </summary>
    [Test]
    public void BothApps_KeepTheirChats_InTheOneSharedDatabase()
    {
        Assert.That(Script, Does.Contain("$ChatsSecret = 'session-store-url'"));
        Assert.That(Script, Does.Contain("Get-StoreValue $Apps['louis-agent-app'].SecretsId $ChatsPasswordKey"));
        Assert.That(Script, Does.Not.Contain("Chats = '"));
    }

    /// <summary>
    /// Every env line the release writes is named for the setting it gives, as the host binds it: a key the app runs
    /// without, the chats' database, and a sign-in provider.
    /// </summary>
    [TestCase("\"          - name: $($key.Replace(':', '__'))\"")]
    [TestCase("\"          - name: Api__Sessions__Url\"")]
    [TestCase("\"          - name: Accounts__${section}__ClientId\"")]
    public void TheRelease_NamesEachEnvLine_ForItsSetting(string text) => Assert.That(Script, Does.Contain(text));

    /// <summary>
    /// Each site's compose service reads its secrets from the file settings.ps1 writes from that site's user secrets,
    /// in the folder up.ps1 hands compose, outside every repository, and stops when either is missing; the script
    /// leaves no old secrets file in config/, which the agents' containers can read.
    /// </summary>
    [TestCase("secrets.site.env", "louis-agent-site")]
    [TestCase("secrets.framework.env", "louis-agent-framework")]
    public void EachSitesSecrets_AreTheFileItsScriptWrites_KeptOutOfGit(string file, string store)
    {
        string docker = Path.Combine(TestPaths.RepoRoot, "src/site/docker");
        var compose = File.ReadAllLines(Path.Combine(docker, "docker-compose.yml")).Select(line => line.Trim())
            .ToArray();
        string script = File.ReadAllText(Path.Combine(docker, "settings.ps1"));
        string secretsFile =
            $"- path: ${{SITE_STACK_SECRETS_FOLDER:?start the sites with pwsh src/site/docker/up.ps1}}/{file}";
        int at = Array.IndexOf(compose, secretsFile);

        Assert.Multiple(() =>
        {
            Assert.That(at, Is.GreaterThanOrEqualTo(0), secretsFile);
            Assert.That(compose.ElementAtOrDefault(at + 1), Is.EqualTo("required: true"),
                "a missing file stops compose");
            Assert.That(script, Does.Contain($"@{{ Store = '{store}'; Target = '{file}'"));
            var lines = script.Split('\n').Select(line => line.Trim()).ToArray();
            Assert.That(lines, Does.Contain("$Written = @('secrets.site.env', 'secrets.framework.env')"));
            Assert.That(lines, Does.Contain("$MayStay = @('.env')"), "only the .env compose reads may stay");
            Assert.That(script, Does.Contain("git -C $Config ls-files"), "what git holds may stay");
            Assert.That(script, Does.Not.Contain("*.env"), "no pattern deletes a file of the person's own");
            Assert.That(NamesSpelledTwoWays(script), Is.Empty, "a name set in two spellings is one variable");
            Assert.That(File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, ".gitignore")),
                Does.Contain("/src/site/secrets/"));
        });
    }

    /// <summary>
    /// The names a script sets, each spelled one way: PowerShell reads <c>$Secrets</c> and <c>$secrets</c> as one, so
    /// two spellings of a name are one variable overwritten.
    /// </summary>
    private static IEnumerable<string> NamesSpelledTwoWays(string script) =>
        script.Split('\n').Select(line => line.Trim())
            .Where(line => line.StartsWith('$') && line.Contains(" = "))
            .Select(line => line[1..line.IndexOf(" = ", StringComparison.Ordinal)])
            .Distinct()
            .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Where(spellings => spellings.Count() > 1)
            .Select(spellings => spellings.Key);

    /// <summary>
    /// The app's yaml names its own app, image, identity placeholder, share and keys, and keeps the markers the
    /// script fills; it names no VM, Mongo or accounts, and it runs the site's image.
    /// </summary>
    [TestCase("name: louis-agent-app")]
    [TestCase("image: acrpulsza.azurecr.io/louis-agent-site:TAG")]
    [TestCase("'APP_IDENTITY_ID': {}")]
    [TestCase("storageName: louis-agent-vol")]
    [TestCase("secretRef: agent-api-key-louis-agent")]
    [TestCase("secretRef: admin-api-key-louis-agent")]
    [TestCase("# SECRETS")]
    [TestCase("# PROVIDERS")]
    public void TheSecondAppsYaml_NamesWhatIsItsOwn(string line) =>
        Assert.That(CodingApp.Select(l => l.Trim()), Does.Contain(line));

    /// <summary>
    /// The framework's site's yaml, each line trimmed; it fails plainly while there is none.
    /// </summary>
    private static List<string> FrameworkApp()
    {
        string path = Path.Combine(TestPaths.RepoRoot, "src/site/deploy/azure/louis-agent-framework-app.yaml");
        Assert.That(File.Exists(path), "src/site/deploy/azure/louis-agent-framework-app.yaml");
        return File.ReadAllLines(path).Select(l => l.Trim()).ToList();
    }

    /// <summary>
    /// The framework's yaml names its own app, image and keys, reads the vault with the shared identity and logs to
    /// the shared share in a folder of its own; it keeps the markers the script fills.
    /// </summary>
    [TestCase("name: louis-agent-framework-app")]
    [TestCase("image: acrpulsza.azurecr.io/louis-agent-site-framework:TAG")]
    [TestCase("'APP_IDENTITY_ID': {}")]
    [TestCase("secretRef: anthropic-api-key")]
    [TestCase("secretRef: agent-api-key-framework")]
    [TestCase("secretRef: admin-api-key-framework")]
    [TestCase("storageName: louis-agent-vol")]
    [TestCase("subPath: framework/logs")]
    [TestCase("mountPath: /logs")]
    [TestCase("# SECRETS")]
    public void TheFrameworksYaml_NamesWhatIsItsOwn_AndWhatItShares(string line) =>
        Assert.That(FrameworkApp(), Does.Contain(line));

    /// <summary>
    /// The framework's site sells nothing: no lead mail, no peers to ask, no VM and no database, and on the share only
    /// its own folders, its logs and its evals' data, never louis-agent.dev's logs/ or data/.
    /// </summary>
    [TestCase("Packs__Leads")]
    [TestCase("RESEND_API_KEY")]
    [TestCase("AGENT_PEERS")]
    [TestCase("subPath: logs")]
    [TestCase("subPath: data")]
    [TestCase("VM_IP")]
    [TestCase("ACCOUNTS_SQL_URL")]
    public void TheFrameworksYaml_HoldsNothingItDoesntUse(string text) =>
        Assert.That(FrameworkApp(), Has.None.Contains(text));

    /// <summary>
    /// The site runs the guide alone, so it mounts no workspace: the image carries the docs and the price
    /// tables, and the share keeps only the logs.
    /// </summary>
    [Test]
    public void TheSitesYaml_MountsTheLogsOnly()
    {
        var lines = CodingApp.Select(l => l.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Not.Contain("- name: WORKSPACE_ROOT").And.Not.Contain("mountPath: /workspace"));
            Assert.That(lines, Does.Contain("mountPath: /logs"));
        });
    }

    /// <summary>
    /// A release numbers its revision from every revision the app has: a revision made outside the script
    /// carries Azure's own name (louis-agent-app--0000001), so the latest alone can't say which vNNN comes next and
    /// the release stopped; the highest vNNN among them all can.
    /// </summary>
    [TestCase("containerapp revision list -n $App -g $AppsGroup --all --query '[].name' -o tsv")]
    [TestCase("Measure-Object -Maximum")]
    public void TheRelease_NumbersFromEveryRevision(string text) => Assert.That(Script, Does.Contain(text));

    /// <summary>
    /// The site runs alone: its yaml points at no VM, no Mongo and no
    /// accounts database, so the VM and the SQL server can go without breaking a release.
    /// </summary>
    [TestCase("VM_IP")]
    [TestCase("EVALS_MONGO_URL")]
    [TestCase("ACCOUNTS_SQL_URL")]
    [TestCase("SEARXNG_URL")]
    [TestCase("BROWSER_URL")]
    public void TheAppsYaml_NeedsNoVmAndNoDatabase(string text) =>
        Assert.That(string.Join("\n", CodingApp), Does.Not.Contain(text));

    /// <summary>
    /// Each site's yaml gives its sonnet profile the same vault key as its anthropic profile, so the sonnet profile
    /// runs on the key the site has for Anthropic.
    /// </summary>
    [TestCase("src/site/deploy/azure/louis-agent-app.yaml")]
    [TestCase("src/site/deploy/azure/louis-agent-framework-app.yaml")]
    public void EachSitesYaml_GivesTheSonnetProfileTheModelKey(string app)
    {
        var lines = File.ReadAllLines(Path.Combine(TestPaths.RepoRoot, app)).Select(line => line.Trim()).ToList();
        int at = lines.IndexOf("- name: Llm__Profiles__sonnet__ApiKey");

        Assert.That(at, Is.GreaterThanOrEqualTo(0), "the line");
        Assert.That(lines.ElementAtOrDefault(at + 1), Is.EqualTo("secretRef: anthropic-api-key"));
    }

    /// <summary>
    /// The guide's mail key: the script copies Packs:Leads:ApiKey from the app's store into the vault, and the
    /// release names it in the app's secrets and env only when the vault holds it, so no hand edit of the yaml.
    /// </summary>
    [TestCase("'Packs:Leads:ApiKey' = 'resend-api-key'")]
    [TestCase("$AppInfo.WhenSet")]
    [TestCase("'          # WHEN SET'")]
    public void TheScript_CarriesTheMailKey_OnlyOnceTheVaultHoldsIt(string text) =>
        Assert.That(Script, Does.Contain(text));

    /// <summary>
    /// Each app's visitor salt, its own in the vault, is carried as the mail key is: copied from the app's store,
    /// and named in the app's yaml only once the vault holds it, so an app runs without one.
    /// </summary>
    [TestCase("'Api:Door:VisitorSalt' = 'visitor-salt-louis-agent'")]
    [TestCase("'Api:Door:VisitorSalt' = 'visitor-salt-framework'")]
    public void TheScript_CarriesEachAppsVisitorSalt_OnlyOnceTheVaultHoldsIt(string text) =>
        Assert.That(Script, Does.Contain(text));

    /// <summary>
    /// The yaml keeps the marker the release fills and never names the mail key itself: a secretRef the vault lacks
    /// fails the whole release.
    /// </summary>
    [Test]
    public void TheSecondAppsYaml_LeavesTheMailKey_ToTheRelease()
    {
        var lines = CodingApp.Select(l => l.Trim()).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(lines, Does.Contain("# WHEN SET"));
            Assert.That(lines, Has.None.EqualTo("secretRef: resend-api-key"));
        });
    }
}
