using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace WebForum.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ConfigureAwaitAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "WF0001";

    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        "Disable context capture when awaiting",
        "Use ConfigureAwait(false) for this async operation",
        "Reliability",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeAwait, SyntaxKind.AwaitExpression);
        context.RegisterSyntaxNodeAction(AnalyzeUsing, SyntaxKind.LocalDeclarationStatement, SyntaxKind.UsingStatement);
        context.RegisterSyntaxNodeAction(AnalyzeEnumeration, SyntaxKind.ForEachStatement, SyntaxKind.ForEachVariableStatement);
    }

    private static void AnalyzeAwait(SyntaxNodeAnalysisContext context) =>
        Check(((AwaitExpressionSyntax)context.Node).Expression, context);

    private static void AnalyzeUsing(SyntaxNodeAnalysisContext context)
    {
        if (context.Node is LocalDeclarationStatementSyntax local && local.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword))
        {
            foreach (var variable in local.Declaration.Variables)
                if (variable.Initializer is { } initializer) Check(initializer.Value, context);
        }
        else if (context.Node is UsingStatementSyntax statement && statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword))
        {
            if (statement.Expression is { } expression) Check(expression, context);
            if (statement.Declaration is { } declaration)
                foreach (var variable in declaration.Variables)
                    if (variable.Initializer is { } initializer) Check(initializer.Value, context);
        }
    }

    private static void AnalyzeEnumeration(SyntaxNodeAnalysisContext context)
    {
        var statement = (CommonForEachStatementSyntax)context.Node;
        if (statement.AwaitKeyword.IsKind(SyntaxKind.AwaitKeyword)) Check(statement.Expression, context);
    }

    private static void Check(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        if (!DisablesContextCapture(expression, context))
            context.ReportDiagnostic(Diagnostic.Create(Rule, expression.GetLocation()));
    }

    private static bool DisablesContextCapture(ExpressionSyntax expression, SyntaxNodeAnalysisContext context)
    {
        while (expression is ParenthesizedExpressionSyntax parenthesized) expression = parenthesized.Expression;
        if (expression is not InvocationExpressionSyntax invocation ||
            invocation.Expression is not MemberAccessExpressionSyntax member) return false;

        // WithCancellation preserves the context-capture configuration of an async enumerable.
        if (member.Name.Identifier.ValueText == "WithCancellation")
            return DisablesContextCapture(member.Expression, context);

        if (member.Name.Identifier.ValueText != "ConfigureAwait" || invocation.ArgumentList.Arguments.Count != 1)
            return false;

        var argument = invocation.ArgumentList.Arguments[0].Expression;
        var value = context.SemanticModel.GetConstantValue(argument, context.CancellationToken);
        return value.HasValue && value.Value is false;
    }
}
