using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace KenChanTools.Checker.Analyzers
{
    /// <summary>
    /// 「使ってはいけない命令」の点検（KCT001）。Unity のコンパイルのときに働き、Editor に警告を出す。
    /// 一覧は、プロジェクトの ProjectSettings/KenChanToolsChecker/BannedApi.txt（1行に「命令の名前 ; 理由」）。
    /// Unity は点検の部品に「…UnityAdditionalFile.txt」（中身はプロジェクトの場所）だけを渡すので、そこから一覧を直に読む。
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class BannedApiAnalyzer : DiagnosticAnalyzer
    {
        static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "KCT001", "使ってはいけない命令", "{0} は使ってはいけない命令です。{1}",
            "KenChanTools.Checker", DiagnosticSeverity.Warning, true);
        
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start =>
            {
                var banned = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var f in start.Options.AdditionalFiles)
                {
                    if (!f.Path.EndsWith("UnityAdditionalFile.txt", StringComparison.OrdinalIgnoreCase)) continue;
                    var root = f.GetText(start.CancellationToken)?.ToString().Trim();
                    if (string.IsNullOrEmpty(root)) continue;
                    var listPath = Path.Combine(root, "ProjectSettings", "KenChanToolsChecker", "BannedApi.txt");
                    if (!File.Exists(listPath)) break;
                    foreach (var raw in File.ReadAllLines(listPath))
                    {
                        var s = raw.Trim();
                        if (s.Length == 0 || s.StartsWith("#")) continue;
                        var semi = s.IndexOf(';');
                        var name = (semi < 0 ? s : s.Substring(0, semi)).Trim();
                        var msg = semi < 0 ? "" : s.Substring(semi + 1).Trim();
                        if (name.Length > 0) banned[name] = msg;
                    }
                    break;
                }
                if (banned.Count == 0) return;
                start.RegisterSyntaxNodeAction(ctx =>
                {
                    var sym = ctx.SemanticModel.GetSymbolInfo(ctx.Node, ctx.CancellationToken).Symbol;
                    if (sym == null) return;
                    if (sym is IMethodSymbol m && m.ReducedFrom != null) sym = m.ReducedFrom;
                    var member = sym.OriginalDefinition;
                    string memberName = member.ContainingType != null
                        ? member.ContainingType.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat.WithGenericsOptions(SymbolDisplayGenericsOptions.None)) + "." + member.Name
                        : null;
                    string typeName = (member as ITypeSymbol ?? member.ContainingType)?.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat.WithGenericsOptions(SymbolDisplayGenericsOptions.None));
                    string hit = null, msg = null;
                    if (memberName != null && banned.TryGetValue(memberName, out msg)) hit = memberName;
                    else if (typeName != null && banned.TryGetValue(typeName, out msg)) hit = typeName;
                    if (hit == null) return;
                    // 型を書いた行では、型の名前と命令の名前の2回ではなく、命令の方で1回だけ知らせる
                    if (ctx.Node.Parent is MemberAccessExpressionSyntax ma && ma.Expression == ctx.Node && member is ITypeSymbol) return;
                    ctx.ReportDiagnostic(Diagnostic.Create(Rule, ctx.Node.GetLocation(), hit, msg));
                }, SyntaxKind.IdentifierName, SyntaxKind.GenericName);
            });
        }
    }
}
