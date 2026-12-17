using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using SafeSharp.IR;

namespace SafeSharp.Frontend.Roslyn;

/// <summary>
/// First allowlist: every syntax node and token must have a supported kind, and modifiers are restricted further by
/// context. Anything not listed is rejected, including syntax in unreachable code.
/// <see cref="SubsetOperationValidator"/> then checks semantics.
/// </summary>
internal sealed class SubsetSyntaxValidator(SemanticModel model, DiagnosticSink sink)
{
    private static readonly FrozenSet<SyntaxKind> AllowedKinds = new[]
    {
        SyntaxKind.CompilationUnit,
        SyntaxKind.ClassDeclaration,
        SyntaxKind.MethodDeclaration,
        SyntaxKind.FieldDeclaration,
        SyntaxKind.ParameterList,
        SyntaxKind.Parameter,
        SyntaxKind.PredefinedType,
        SyntaxKind.ArrayType,
        SyntaxKind.ArrayRankSpecifier,
        SyntaxKind.OmittedArraySizeExpression,
        SyntaxKind.IdentifierName,
        SyntaxKind.RefType,
        SyntaxKind.ScopedType,
        SyntaxKind.RefExpression,
        SyntaxKind.Block,
        SyntaxKind.LocalDeclarationStatement,
        SyntaxKind.VariableDeclaration,
        SyntaxKind.VariableDeclarator,
        SyntaxKind.EqualsValueClause,
        SyntaxKind.ExpressionStatement,
        SyntaxKind.ReturnStatement,
        SyntaxKind.IfStatement,
        SyntaxKind.ElseClause,
        SyntaxKind.WhileStatement,
        SyntaxKind.InvocationExpression,
        SyntaxKind.ObjectCreationExpression,
        SyntaxKind.ArrayCreationExpression,
        SyntaxKind.ElementAccessExpression,
        SyntaxKind.BracketedArgumentList,
        SyntaxKind.SimpleMemberAccessExpression,
        SyntaxKind.ArgumentList,
        SyntaxKind.Argument,
        SyntaxKind.ParenthesizedExpression,
        SyntaxKind.SimpleAssignmentExpression,
        SyntaxKind.NumericLiteralExpression,
        SyntaxKind.TrueLiteralExpression,
        SyntaxKind.FalseLiteralExpression,
        SyntaxKind.AddExpression,
        SyntaxKind.SubtractExpression,
        SyntaxKind.MultiplyExpression,
        SyntaxKind.UnaryMinusExpression,
        SyntaxKind.LogicalNotExpression,
        SyntaxKind.LogicalAndExpression,
        SyntaxKind.LogicalOrExpression,
        SyntaxKind.EqualsExpression,
        SyntaxKind.NotEqualsExpression,
        SyntaxKind.LessThanExpression,
        SyntaxKind.LessThanOrEqualExpression,
        SyntaxKind.GreaterThanExpression,
        SyntaxKind.GreaterThanOrEqualExpression,
    }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> AllowedTokens = new[]
    {
        SyntaxKind.IdentifierToken,
        SyntaxKind.NumericLiteralToken,
        SyntaxKind.EndOfFileToken,
        SyntaxKind.PublicKeyword,
        SyntaxKind.InternalKeyword,
        SyntaxKind.PrivateKeyword,
        SyntaxKind.StaticKeyword,
        SyntaxKind.SealedKeyword,
        SyntaxKind.ClassKeyword,
        SyntaxKind.NewKeyword,
        SyntaxKind.RefKeyword,
        SyntaxKind.InKeyword,
        SyntaxKind.ReadOnlyKeyword,
        SyntaxKind.ScopedKeyword,
        SyntaxKind.IntKeyword,
        SyntaxKind.BoolKeyword,
        SyntaxKind.VoidKeyword,
        SyntaxKind.TrueKeyword,
        SyntaxKind.FalseKeyword,
        SyntaxKind.IfKeyword,
        SyntaxKind.ElseKeyword,
        SyntaxKind.WhileKeyword,
        SyntaxKind.ReturnKeyword,
        SyntaxKind.OpenBraceToken,
        SyntaxKind.CloseBraceToken,
        SyntaxKind.OpenParenToken,
        SyntaxKind.CloseParenToken,
        SyntaxKind.OpenBracketToken,
        SyntaxKind.CloseBracketToken,
        SyntaxKind.OmittedArraySizeExpressionToken,
        SyntaxKind.SemicolonToken,
        SyntaxKind.CommaToken,
        SyntaxKind.DotToken,
        SyntaxKind.EqualsToken,
        SyntaxKind.PlusToken,
        SyntaxKind.MinusToken,
        SyntaxKind.AsteriskToken,
        SyntaxKind.ExclamationToken,
        SyntaxKind.AmpersandAmpersandToken,
        SyntaxKind.BarBarToken,
        SyntaxKind.EqualsEqualsToken,
        SyntaxKind.ExclamationEqualsToken,
        SyntaxKind.LessThanToken,
        SyntaxKind.LessThanEqualsToken,
        SyntaxKind.GreaterThanToken,
        SyntaxKind.GreaterThanEqualsToken,
    }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> ClassModifiers =
        new[] { SyntaxKind.StaticKeyword, SyntaxKind.SealedKeyword, SyntaxKind.PublicKeyword, SyntaxKind.InternalKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> FieldModifiers =
        new[] { SyntaxKind.PublicKeyword, SyntaxKind.InternalKeyword, SyntaxKind.PrivateKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> MethodModifiers =
        new[] { SyntaxKind.StaticKeyword, SyntaxKind.PublicKeyword, SyntaxKind.InternalKeyword, SyntaxKind.PrivateKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> ParameterModifiers =
        new[] { SyntaxKind.RefKeyword, SyntaxKind.InKeyword, SyntaxKind.ScopedKeyword }.ToFrozenSet();

    public void Validate(CompilationUnitSyntax root)
    {
        foreach (var trivia in root.DescendantTrivia())
        {
            if (trivia.IsDirective)
            {
                Unsupported("preprocessor directives", trivia.GetLocation());
            }
        }

        Visit(root);
        if (sink.HasErrors)
        {
            return; // Tokens of rejected nodes would only repeat the same errors.
        }

        foreach (var token in root.DescendantTokens())
        {
            if (!AllowedTokens.Contains(token.Kind()))
            {
                Unsupported($"token '{token.ValueText}'", token.GetLocation());
            }
        }
    }

    private void Visit(SyntaxNode node)
    {
        if (!AllowedKinds.Contains(node.Kind()))
        {
            Unsupported($"C# syntax '{node.Kind()}'", node.GetLocation());
            return;
        }

        bool descend = node switch
        {
            ClassDeclarationSyntax type => VisitClass(type),
            MethodDeclarationSyntax method => VisitMethod(method),
            FieldDeclarationSyntax field => VisitField(field),
            ParameterSyntax parameter => VisitParameter(parameter),
            PredefinedTypeSyntax type => VisitPredefinedType(type),
            RefExpressionSyntax reference => VisitRefExpression(reference),
            LocalDeclarationStatementSyntax local => VisitLocalDeclaration(local),
            InvocationExpressionSyntax invocation => VisitInvocation(invocation),
            ObjectCreationExpressionSyntax creation => VisitObjectCreation(creation),
            MemberAccessExpressionSyntax access => VisitMemberAccess(access),
            ElementAccessExpressionSyntax access => CheckReceiver(access, access.Expression, "element access on"),
            _ => true,
        };

        if (descend)
        {
            foreach (var child in node.ChildNodes())
            {
                Visit(child);
            }
        }
    }

    private bool VisitClass(ClassDeclarationSyntax type)
    {
        if (type.Parent is not CompilationUnitSyntax)
        {
            Unsupported("nested types", type.Identifier.GetLocation());
            return false;
        }

        if (!CheckModifiers("class", type.Modifiers, ClassModifiers))
        {
            return false;
        }

        if (type.ParameterList is not null)
        {
            Unsupported("primary constructors", type.ParameterList.GetLocation());
            return false;
        }

        if (IsStatic(type) && type.Identifier.ValueText != RoslynFrontend.EntryPointClass)
        {
            Unsupported($"a static class other than '{RoslynFrontend.EntryPointClass}'", type.Identifier.GetLocation());
            return false;
        }

        if (!IsStatic(type) && !type.Modifiers.Any(SyntaxKind.SealedKeyword))
        {
            Unsupported("a class that is neither static nor sealed", type.Identifier.GetLocation());
            return false;
        }

        return true;
    }

    private static bool IsStatic(SyntaxNode? type) =>
        type is ClassDeclarationSyntax declaration && declaration.Modifiers.Any(SyntaxKind.StaticKeyword);

    private bool VisitMethod(MethodDeclarationSyntax method)
    {
        if (!IsStatic(method.Parent))
        {
            Unsupported("methods outside the entry point class", method.Identifier.GetLocation());
            return false;
        }

        if (method.ReturnType is RefTypeSyntax reference)
        {
            Unsupported("reference return types", reference.GetLocation());
            return false;
        }

        return CheckModifiers("method", method.Modifiers, MethodModifiers);
    }

    private bool VisitField(FieldDeclarationSyntax field)
    {
        if (IsStatic(field.Parent))
        {
            Unsupported("fields in a static class", field.GetLocation());
            return false;
        }

        if (!CheckModifiers("field", field.Modifiers, FieldModifiers))
        {
            return false;
        }

        if (field.Declaration.Variables.FirstOrDefault(v => v.Initializer is not null) is { } initialized)
        {
            Unsupported("field initializers", initialized.GetLocation());
            return false;
        }

        return true;
    }

    private bool CheckModifiers(string what, SyntaxTokenList modifiers, FrozenSet<SyntaxKind> allowed)
    {
        bool valid = true;
        foreach (var modifier in modifiers)
        {
            if (!allowed.Contains(modifier.Kind()))
            {
                Unsupported($"{what} modifier '{modifier.ValueText}'", modifier.GetLocation());
                valid = false;
            }
        }

        return valid;
    }

    private bool VisitParameter(ParameterSyntax parameter)
    {
        if (!CheckModifiers("parameter", parameter.Modifiers, ParameterModifiers))
        {
            return false;
        }

        if (parameter.Default is { } defaultValue)
        {
            Unsupported("optional parameters", defaultValue.GetLocation());
            return false;
        }

        return true;
    }

    private bool VisitPredefinedType(PredefinedTypeSyntax type)
    {
        if (type.Keyword.Kind() is SyntaxKind.IntKeyword or SyntaxKind.BoolKeyword or SyntaxKind.VoidKeyword)
        {
            return true;
        }

        Unsupported($"type '{type.Keyword.ValueText}'", type.GetLocation());
        return false;
    }

    /// <summary>A reference is bound by its declaration only, never by an assignment.</summary>
    private bool VisitRefExpression(RefExpressionSyntax reference)
    {
        if (reference.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax })
        {
            return true;
        }

        Unsupported($"C# syntax '{reference.Kind()}' outside a reference declaration", reference.GetLocation());
        return false;
    }

    private bool VisitLocalDeclaration(LocalDeclarationStatementSyntax local)
    {
        if (local.Modifiers.Count > 0)
        {
            Unsupported($"local modifier '{local.Modifiers[0].ValueText}'", local.Modifiers[0].GetLocation());
            return false;
        }

        if (!local.UsingKeyword.IsKind(SyntaxKind.None) || !local.AwaitKeyword.IsKind(SyntaxKind.None))
        {
            Unsupported("using declarations", local.GetLocation());
            return false;
        }

        return true;
    }

    private bool VisitInvocation(InvocationExpressionSyntax invocation)
    {
        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary } target)
        {
            Unsupported("invocation of anything other than an ordinary method", invocation.GetLocation());
            return false;
        }

        if (!SymbolEqualityComparer.Default.Equals(target.ContainingAssembly, model.Compilation.Assembly))
        {
            sink.Error(
                DiagnosticCodes.UnverifiedCall,
                $"call to '{target.ToDisplayString()}' is not verified; only methods declared in this program can be called",
                invocation.GetLocation());
            return false;
        }

        return true;
    }

    private bool VisitObjectCreation(ObjectCreationExpressionSyntax creation)
    {
        if (creation.Initializer is { } initializer)
        {
            Unsupported("object initializers", initializer.GetLocation());
            return false;
        }

        // A qualified name can only refer to a library type, because the program has no namespaces or nested types.
        if (creation.Type is not (IdentifierNameSyntax or PredefinedTypeSyntax))
        {
            Unsupported($"type '{creation.Type}'", creation.Type.GetLocation());
            return false;
        }

        return true;
    }

    private bool VisitMemberAccess(MemberAccessExpressionSyntax access)
    {
        var member = model.GetSymbolInfo(access).Symbol;
        bool isOwnField = member is IFieldSymbol { IsStatic: false }
            && SymbolEqualityComparer.Default.Equals(member.ContainingAssembly, model.Compilation.Assembly);
        if (!isOwnField && !SubsetOperationValidator.IsArrayLength(member))
        {
            Unsupported($"C# syntax '{access.Kind()}'", access.GetLocation());
            return false;
        }

        return CheckReceiver(access, access.Expression, isOwnField ? "field access on" : "length of");
    }

    private bool CheckReceiver(ExpressionSyntax access, ExpressionSyntax receiver, string what)
    {
        while (receiver is ParenthesizedExpressionSyntax parenthesized)
        {
            receiver = parenthesized.Expression;
        }

        // An unsupported kind of expression is reported for what it is when it is visited.
        if (receiver is not IdentifierNameSyntax && AllowedKinds.Contains(receiver.Kind()))
        {
            Unsupported($"{what} anything other than a local or parameter", access.GetLocation());
            return false;
        }

        return true;
    }

    private void Unsupported(string what, Location location) => sink.Unsupported(what, location);
}
