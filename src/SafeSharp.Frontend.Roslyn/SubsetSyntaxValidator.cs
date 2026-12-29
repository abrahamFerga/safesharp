using System.Collections.Frozen;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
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
        SyntaxKind.UsingDirective,
        SyntaxKind.NamespaceDeclaration,
        SyntaxKind.FileScopedNamespaceDeclaration,
        SyntaxKind.QualifiedName,
        SyntaxKind.ClassDeclaration,
        SyntaxKind.StructDeclaration,
        SyntaxKind.UnionDeclaration,
        SyntaxKind.RecordStructDeclaration,
        SyntaxKind.InterfaceDeclaration,
        SyntaxKind.AttributeList,
        SyntaxKind.Attribute,
        SyntaxKind.DelegateDeclaration,
        SyntaxKind.EnumDeclaration,
        SyntaxKind.EnumMemberDeclaration,
        SyntaxKind.BaseList,
        SyntaxKind.SimpleBaseType,
        SyntaxKind.TypeParameterList,
        SyntaxKind.TypeParameter,
        SyntaxKind.TypeParameterConstraintClause,
        SyntaxKind.TypeConstraint,
        SyntaxKind.GenericName,
        SyntaxKind.TypeArgumentList,
        SyntaxKind.MethodDeclaration,
        SyntaxKind.LocalFunctionStatement,
        SyntaxKind.ConstructorDeclaration,
        SyntaxKind.OperatorDeclaration,
        SyntaxKind.FieldDeclaration,
        SyntaxKind.PropertyDeclaration,
        SyntaxKind.IndexerDeclaration,
        SyntaxKind.AccessorList,
        SyntaxKind.GetAccessorDeclaration,
        SyntaxKind.SetAccessorDeclaration,
        SyntaxKind.InitAccessorDeclaration,
        SyntaxKind.ArrowExpressionClause,
        SyntaxKind.ParameterList,
        SyntaxKind.BracketedParameterList,
        SyntaxKind.Parameter,
        SyntaxKind.PredefinedType,
        SyntaxKind.ArrayType,
        SyntaxKind.NullableType,
        SyntaxKind.TupleType,
        SyntaxKind.TupleElement,
        SyntaxKind.TupleExpression,
        SyntaxKind.WithExpression,
        SyntaxKind.WithInitializerExpression,
        SyntaxKind.ArrayRankSpecifier,
        SyntaxKind.OmittedArraySizeExpression,
        SyntaxKind.IdentifierName,
        SyntaxKind.RefType,
        SyntaxKind.ScopedType,
        SyntaxKind.RefExpression,
        SyntaxKind.Block,
        SyntaxKind.EmptyStatement,
        SyntaxKind.LocalDeclarationStatement,
        SyntaxKind.VariableDeclaration,
        SyntaxKind.VariableDeclarator,
        SyntaxKind.EqualsValueClause,
        SyntaxKind.ExpressionStatement,
        SyntaxKind.ReturnStatement,
        SyntaxKind.YieldReturnStatement,
        SyntaxKind.YieldBreakStatement,
        SyntaxKind.IfStatement,
        SyntaxKind.ElseClause,
        SyntaxKind.WhileStatement,
        SyntaxKind.DoStatement,
        SyntaxKind.ForStatement,
        SyntaxKind.ForEachStatement,
        SyntaxKind.UsingStatement,
        SyntaxKind.ForEachVariableStatement,
        SyntaxKind.BreakStatement,
        SyntaxKind.ContinueStatement,
        SyntaxKind.SwitchStatement,
        SyntaxKind.SwitchSection,
        SyntaxKind.CaseSwitchLabel,
        SyntaxKind.CasePatternSwitchLabel,
        SyntaxKind.DefaultSwitchLabel,
        SyntaxKind.SimpleLambdaExpression,
        SyntaxKind.ParenthesizedLambdaExpression,
        SyntaxKind.InvocationExpression,
        SyntaxKind.ObjectCreationExpression,
        SyntaxKind.ImplicitObjectCreationExpression,
        SyntaxKind.ObjectInitializerExpression,
        SyntaxKind.CollectionInitializerExpression,
        SyntaxKind.ComplexElementInitializerExpression,
        SyntaxKind.ImplicitElementAccess,
        SyntaxKind.ArrayCreationExpression,
        SyntaxKind.ImplicitArrayCreationExpression,
        SyntaxKind.ArrayInitializerExpression,
        SyntaxKind.StackAllocArrayCreationExpression, // Only for a span, as the three after it, see ADR-0050.
        SyntaxKind.ImplicitStackAllocArrayCreationExpression,
        SyntaxKind.CollectionExpression,
        SyntaxKind.ExpressionElement,
        SyntaxKind.Utf8StringLiteralExpression,
        SyntaxKind.ElementAccessExpression,
        SyntaxKind.BracketedArgumentList,
        SyntaxKind.SimpleMemberAccessExpression,
        SyntaxKind.ThisExpression,
        SyntaxKind.ArgumentList,
        SyntaxKind.Argument,
        SyntaxKind.NameColon,
        SyntaxKind.DeclarationExpression,
        SyntaxKind.SingleVariableDesignation,
        SyntaxKind.ParenthesizedVariableDesignation,
        SyntaxKind.DiscardDesignation,
        SyntaxKind.ParenthesizedExpression,
        SyntaxKind.CastExpression,
        SyntaxKind.CheckedExpression,
        SyntaxKind.UncheckedExpression,
        SyntaxKind.CheckedStatement,
        SyntaxKind.ThrowStatement,
        SyntaxKind.ThrowExpression,
        SyntaxKind.UncheckedStatement,
        SyntaxKind.ConditionalExpression,
        SyntaxKind.DefaultExpression,
        SyntaxKind.DefaultLiteralExpression,
        SyntaxKind.SimpleAssignmentExpression,
        SyntaxKind.AddAssignmentExpression,
        SyntaxKind.SubtractAssignmentExpression,
        SyntaxKind.MultiplyAssignmentExpression,
        SyntaxKind.DivideAssignmentExpression,
        SyntaxKind.ModuloAssignmentExpression,
        SyntaxKind.AndAssignmentExpression,
        SyntaxKind.OrAssignmentExpression,
        SyntaxKind.ExclusiveOrAssignmentExpression,
        SyntaxKind.LeftShiftAssignmentExpression,
        SyntaxKind.RightShiftAssignmentExpression,
        SyntaxKind.UnsignedRightShiftAssignmentExpression,
        SyntaxKind.PreIncrementExpression,
        SyntaxKind.PreDecrementExpression,
        SyntaxKind.PostIncrementExpression,
        SyntaxKind.PostDecrementExpression,
        SyntaxKind.NumericLiteralExpression,
        SyntaxKind.CharacterLiteralExpression,
        SyntaxKind.StringLiteralExpression,
        SyntaxKind.TrueLiteralExpression,
        SyntaxKind.FalseLiteralExpression,
        SyntaxKind.NullLiteralExpression,
        SyntaxKind.SuppressNullableWarningExpression,
        SyntaxKind.CoalesceExpression,
        SyntaxKind.CoalesceAssignmentExpression,
        SyntaxKind.IsPatternExpression,
        SyntaxKind.ConstantPattern,
        SyntaxKind.NotPattern,
        SyntaxKind.AndPattern,
        SyntaxKind.OrPattern,
        SyntaxKind.ParenthesizedPattern,
        SyntaxKind.RelationalPattern,
        SyntaxKind.TypePattern,
        SyntaxKind.DeclarationPattern,
        SyntaxKind.RecursivePattern,
        SyntaxKind.PropertyPatternClause,
        SyntaxKind.DiscardPattern,
        SyntaxKind.VarPattern,
        SyntaxKind.PositionalPatternClause,
        SyntaxKind.Subpattern,
        SyntaxKind.ExpressionColon,
        SyntaxKind.ListPattern,
        SyntaxKind.SlicePattern,
        SyntaxKind.WhenClause,
        SyntaxKind.IndexExpression,
        SyntaxKind.RangeExpression,
        SyntaxKind.CollectionExpression,
        SyntaxKind.ExpressionElement,
        SyntaxKind.ConditionalAccessExpression,
        SyntaxKind.MemberBindingExpression,
        SyntaxKind.ElementBindingExpression,
        SyntaxKind.GotoStatement,
        SyntaxKind.LabeledStatement,
        SyntaxKind.NameEquals,
        SyntaxKind.IsExpression,
        SyntaxKind.SwitchExpression,
        SyntaxKind.SwitchExpressionArm,
        SyntaxKind.InterpolatedStringExpression,
        SyntaxKind.InterpolatedStringText,
        SyntaxKind.Interpolation,
        SyntaxKind.InterpolationAlignmentClause,
        SyntaxKind.InterpolationFormatClause,
        SyntaxKind.AddExpression,
        SyntaxKind.SubtractExpression,
        SyntaxKind.MultiplyExpression,
        SyntaxKind.DivideExpression,
        SyntaxKind.ModuloExpression,
        SyntaxKind.BitwiseAndExpression,
        SyntaxKind.BitwiseOrExpression,
        SyntaxKind.ExclusiveOrExpression,
        SyntaxKind.LeftShiftExpression,
        SyntaxKind.RightShiftExpression,
        SyntaxKind.UnsignedRightShiftExpression,
        SyntaxKind.UnaryPlusExpression,
        SyntaxKind.UnaryMinusExpression,
        SyntaxKind.BitwiseNotExpression,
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
        SyntaxKind.CharacterLiteralToken,
        SyntaxKind.StringLiteralToken,
        SyntaxKind.Utf8StringLiteralToken,
        SyntaxKind.EndOfFileToken,
        SyntaxKind.OmittedArraySizeExpressionToken,
        SyntaxKind.InterpolatedStringStartToken,
        SyntaxKind.InterpolatedStringEndToken,
        SyntaxKind.InterpolatedStringTextToken,
        SyntaxKind.PublicKeyword,
        SyntaxKind.InternalKeyword,
        SyntaxKind.PrivateKeyword,
        SyntaxKind.StaticKeyword,
        SyntaxKind.SealedKeyword,
        SyntaxKind.ReadOnlyKeyword,
        SyntaxKind.ConstKeyword,
        SyntaxKind.UsingKeyword,
        SyntaxKind.NamespaceKeyword,
        SyntaxKind.ClassKeyword,
        SyntaxKind.StructKeyword,
        SyntaxKind.RecordKeyword,
        SyntaxKind.WithKeyword,
        SyntaxKind.UnionKeyword,
        SyntaxKind.EnumKeyword,
        SyntaxKind.InterfaceKeyword,
        SyntaxKind.DelegateKeyword,
        SyntaxKind.WhereKeyword,
        SyntaxKind.GetKeyword,
        SyntaxKind.SetKeyword,
        SyntaxKind.InitKeyword,
        SyntaxKind.NewKeyword,
        SyntaxKind.StackAllocKeyword,
        SyntaxKind.OperatorKeyword,
        SyntaxKind.ThisKeyword,
        SyntaxKind.DefaultKeyword,
        SyntaxKind.CheckedKeyword,
        SyntaxKind.ThrowKeyword,
        SyntaxKind.UncheckedKeyword,
        SyntaxKind.RefKeyword,
        SyntaxKind.InKeyword,
        SyntaxKind.OutKeyword,
        SyntaxKind.ScopedKeyword,
        SyntaxKind.BoolKeyword,
        SyntaxKind.CharKeyword,
        SyntaxKind.SByteKeyword,
        SyntaxKind.ByteKeyword,
        SyntaxKind.ShortKeyword,
        SyntaxKind.UShortKeyword,
        SyntaxKind.IntKeyword,
        SyntaxKind.UIntKeyword,
        SyntaxKind.LongKeyword,
        SyntaxKind.ULongKeyword,
        SyntaxKind.FloatKeyword,
        SyntaxKind.DoubleKeyword,
        SyntaxKind.StringKeyword,
        SyntaxKind.VoidKeyword,
        SyntaxKind.TrueKeyword,
        SyntaxKind.FalseKeyword,
        SyntaxKind.NullKeyword,
        SyntaxKind.IsKeyword,
        SyntaxKind.NotKeyword,
        SyntaxKind.AndKeyword,
        SyntaxKind.OrKeyword,
        SyntaxKind.IfKeyword,
        SyntaxKind.ElseKeyword,
        SyntaxKind.WhileKeyword,
        SyntaxKind.DoKeyword,
        SyntaxKind.ForKeyword,
        SyntaxKind.ForEachKeyword,
        SyntaxKind.UnderscoreToken,
        SyntaxKind.BreakKeyword,
        SyntaxKind.ContinueKeyword,
        SyntaxKind.SwitchKeyword,
        SyntaxKind.WhenKeyword,
        SyntaxKind.VarKeyword,
        SyntaxKind.DotDotToken,
        SyntaxKind.QuestionQuestionEqualsToken,
        SyntaxKind.GotoKeyword,
        SyntaxKind.AbstractKeyword,
        SyntaxKind.ParamsKeyword,
        SyntaxKind.SingleLineRawStringLiteralToken,
        SyntaxKind.MultiLineRawStringLiteralToken,
        SyntaxKind.InterpolatedVerbatimStringStartToken,
        SyntaxKind.InterpolatedSingleLineRawStringStartToken,
        SyntaxKind.InterpolatedMultiLineRawStringStartToken,
        SyntaxKind.InterpolatedRawStringEndToken,
        SyntaxKind.CaseKeyword,
        SyntaxKind.ReturnKeyword,
        SyntaxKind.YieldKeyword,
        SyntaxKind.OpenBraceToken,
        SyntaxKind.CloseBraceToken,
        SyntaxKind.OpenParenToken,
        SyntaxKind.CloseParenToken,
        SyntaxKind.OpenBracketToken,
        SyntaxKind.CloseBracketToken,
        SyntaxKind.SemicolonToken,
        SyntaxKind.CommaToken,
        SyntaxKind.DotToken,
        SyntaxKind.ColonToken,
        SyntaxKind.QuestionToken,
        SyntaxKind.EqualsGreaterThanToken,
        SyntaxKind.EqualsToken,
        SyntaxKind.PlusEqualsToken,
        SyntaxKind.MinusEqualsToken,
        SyntaxKind.AsteriskEqualsToken,
        SyntaxKind.SlashEqualsToken,
        SyntaxKind.PercentEqualsToken,
        SyntaxKind.AmpersandEqualsToken,
        SyntaxKind.BarEqualsToken,
        SyntaxKind.CaretEqualsToken,
        SyntaxKind.LessThanLessThanEqualsToken,
        SyntaxKind.GreaterThanGreaterThanEqualsToken,
        SyntaxKind.GreaterThanGreaterThanGreaterThanEqualsToken,
        SyntaxKind.PlusPlusToken,
        SyntaxKind.MinusMinusToken,
        SyntaxKind.PlusToken,
        SyntaxKind.MinusToken,
        SyntaxKind.AsteriskToken,
        SyntaxKind.SlashToken,
        SyntaxKind.PercentToken,
        SyntaxKind.AmpersandToken,
        SyntaxKind.BarToken,
        SyntaxKind.CaretToken,
        SyntaxKind.TildeToken,
        SyntaxKind.LessThanLessThanToken,
        SyntaxKind.GreaterThanGreaterThanToken,
        SyntaxKind.GreaterThanGreaterThanGreaterThanToken,
        SyntaxKind.ExclamationToken,
        SyntaxKind.AmpersandAmpersandToken,
        SyntaxKind.BarBarToken,
        SyntaxKind.QuestionQuestionToken,
        SyntaxKind.EqualsEqualsToken,
        SyntaxKind.ExclamationEqualsToken,
        SyntaxKind.LessThanToken,
        SyntaxKind.LessThanEqualsToken,
        SyntaxKind.GreaterThanToken,
        SyntaxKind.GreaterThanEqualsToken,
    }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> Accessibility =
        new[] { SyntaxKind.PublicKeyword, SyntaxKind.InternalKeyword, SyntaxKind.PrivateKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> ClassModifiers = With(SyntaxKind.StaticKeyword, SyntaxKind.SealedKeyword);

    private static readonly FrozenSet<SyntaxKind> StructModifiers = With(SyntaxKind.ReadOnlyKeyword);

    private static readonly FrozenSet<SyntaxKind> FieldModifiers = With(SyntaxKind.ReadOnlyKeyword, SyntaxKind.ConstKeyword, SyntaxKind.StaticKeyword);

    private static readonly FrozenSet<SyntaxKind> MethodModifiers = With(SyntaxKind.StaticKeyword, SyntaxKind.ReadOnlyKeyword);

    private static readonly FrozenSet<SyntaxKind> InterfaceMethodModifiers = With(SyntaxKind.StaticKeyword, SyntaxKind.AbstractKeyword);

    private static readonly FrozenSet<SyntaxKind> LocalFunctionModifiers = new[] { SyntaxKind.StaticKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> PropertyModifiers = With(SyntaxKind.ReadOnlyKeyword);

    private static readonly FrozenSet<SyntaxKind> LambdaModifiers = new[] { SyntaxKind.StaticKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> LocalModifiers = new[] { SyntaxKind.ConstKeyword }.ToFrozenSet();

    private static readonly FrozenSet<SyntaxKind> ParameterModifiers =
        new[] { SyntaxKind.RefKeyword, SyntaxKind.InKeyword, SyntaxKind.OutKeyword, SyntaxKind.ScopedKeyword, SyntaxKind.ThisKeyword, SyntaxKind.ParamsKeyword }.ToFrozenSet();

    private static FrozenSet<SyntaxKind> With(params SyntaxKind[] kinds) => Accessibility.Concat(kinds).ToFrozenSet();

    public void Validate(CompilationUnitSyntax root)
    {
        int before = sink.Count;
        foreach (var trivia in root.DescendantTrivia())
        {
            if (trivia.IsDirective)
            {
                Unsupported("preprocessor directives", trivia.GetLocation());
            }
        }

        Visit(root);
        if (sink.Count > before)
        {
            return; // Tokens of rejected nodes would only repeat the same errors.
        }

        foreach (var token in root.DescendantTokens(n => !IsUnused(n) && !(n is InvocationExpressionSyntax invocation && IsNameOf(invocation))))
        {
            if (!AllowedTokens.Contains(token.Kind()) && !IsSupportedOverride(token))
            {
                Unsupported($"token '{token.ValueText}'", token.GetLocation());
            }
            else if (HasEscapeE(token))
            {
                Unsupported("escape sequence '\\e'", token.GetLocation());
            }
        }
    }

    /// <summary>
    /// The escape sequence \e of C# 13 (ADR-0020). It only spells the character U+001B, which \u001b and \x1b also give,
    /// but C# 13 to 15 stay outside the subset, so a program cannot depend on that version through it either. A
    /// backslash is no escape in a verbatim or raw string, interpolated or not.
    /// </summary>
    private static bool HasEscapeE(SyntaxToken token)
    {
        bool verbatim = token.Kind() switch
        {
            SyntaxKind.CharacterLiteralToken => false,
            SyntaxKind.StringLiteralToken => token.Text.StartsWith('@'),
            SyntaxKind.InterpolatedStringTextToken =>
                (token.Parent is InterpolationFormatClauseSyntax { Parent: var hole } ? hole : token.Parent)?.Parent is not InterpolatedStringExpressionSyntax text
                || !text.StringStartToken.IsKind(SyntaxKind.InterpolatedStringStartToken),
            _ => true,
        };
        if (verbatim)
        {
            return false;
        }

        string source = token.Text;
        for (int i = 0; i < source.Length - 1; i++)
        {
            if (source[i] == '\\')
            {
                if (source[i + 1] == 'e')
                {
                    return true;
                }

                i++; // The escaped character, which may itself be a backslash.
            }
        }

        return false;
    }

    private void Visit(SyntaxNode node)
    {
        if (!AllowedKinds.Contains(node.Kind()))
        {
            Unsupported(
                node switch
                {
                    AnonymousMethodExpressionSyntax => "an anonymous method; write a lambda expression, as in 'x => x + 1'",
                    QueryExpressionSyntax => "a LINQ query; write a loop",
                    ClassOrStructConstraintSyntax { RawKind: (int)SyntaxKind.StructConstraint, Parent: TypeParameterConstraintClauseSyntax { Name: var parameter } } =>
                        $"C# syntax 'StructConstraint'; write 'where {parameter} : unmanaged'",
                    SpreadElementSyntax => "'..' in a collection expression; add the elements in a loop",
                    ExtensionBlockDeclarationSyntax => "an 'extension' block; write a static method with a 'this' parameter",
                    GotoStatementSyntax => "'goto' to another section of a 'switch'; put the common code into a method",
                    RecordDeclarationSyntax => "a record class, because it compares objects by their values and 'with' would copy the objects in it; use 'record struct', or a sealed class with a method that compares",
                    _ => $"C# syntax '{node.Kind()}'",
                },
                node.GetLocation());
            return;
        }

        bool descend = node switch
        {
            UsingDirectiveSyntax directive => VisitUsing(directive),
            ClassDeclarationSyntax type => VisitClass(type),
            StructDeclarationSyntax type => VisitType("struct", type, StructModifiers),
            RecordDeclarationSyntax type => VisitRecordStruct(type),
            UnionDeclarationSyntax type => VisitType("union", type, Accessibility),
            EnumDeclarationSyntax type => VisitType("enum", type, Accessibility),
            InterfaceDeclarationSyntax type => VisitType("interface", type, Accessibility),
            AttributeListSyntax attributes => VisitAttributes(attributes),
            DelegateDeclarationSyntax type => VisitDelegate(type),
            LambdaExpressionSyntax lambda => CheckModifiers("lambda", lambda.Modifiers, LambdaModifiers),
            MethodDeclarationSyntax method => VisitMethod(method),
            LocalFunctionStatementSyntax function => CheckModifiers("local function", function.Modifiers, LocalFunctionModifiers),
            ConstructorDeclarationSyntax constructor => VisitConstructor(constructor),
            OperatorDeclarationSyntax @operator => VisitOperator(@operator),
            FieldDeclarationSyntax field => CheckModifiers("field", field.Modifiers, FieldModifiers),
            BasePropertyDeclarationSyntax property => VisitProperty(property),
            AccessorDeclarationSyntax accessor => CheckModifiers("accessor", accessor.Modifiers, PropertyModifiers),
            ParameterSyntax parameter => CheckModifiers("parameter", parameter.Modifiers, ParameterModifiers),
            PredefinedTypeSyntax type => VisitPredefinedType(type),
            NullableTypeSyntax type => VisitNullableType(type),
            TupleTypeSyntax type => VisitTupleType(type),
            ArrayTypeSyntax type => VisitArrayType(type, model.GetTypeInfo(type).Type),
            ImplicitArrayCreationExpressionSyntax creation => VisitArrayType(creation, model.GetTypeInfo(creation).Type),
            GenericNameSyntax name => VisitGenericName(name),
            RefExpressionSyntax reference => VisitRefExpression(reference),
            LocalDeclarationStatementSyntax local => VisitLocalDeclaration(local),
            UsingStatementSyntax @using => VisitUsing(@using),
            CommonForEachStatementSyntax loop => VisitForEach(loop),
            BreakStatementSyntax or ContinueStatementSyntax => VisitLeaving((StatementSyntax)node),
            InvocationExpressionSyntax invocation => !IsNameOf(invocation) && VisitInvocation(invocation),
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

    /// <summary>C# 15 can name the loop, see ADR-0020.</summary>
    private bool VisitLeaving(StatementSyntax statement)
    {
        if (!statement.DescendantTokens().Any(t => t.IsKind(SyntaxKind.IdentifierToken)))
        {
            return true;
        }

        Unsupported($"'{statement.GetFirstToken().ValueText}' with a label; use 'goto' and a label behind the loop, or at the end of its body", statement.GetLocation());
        return false;
    }

    private bool VisitUsing(UsingDirectiveSyntax directive)
    {
        if (directive.GlobalKeyword.IsKind(SyntaxKind.None) && directive.UnsafeKeyword.IsKind(SyntaxKind.None))
        {
            return true;
        }

        Unsupported("a 'using' directive that is 'global' or 'unsafe'", directive.GetLocation());
        return false;
    }

    private bool VisitDelegate(DelegateDeclarationSyntax type)
    {
        if (type.Parent is BaseTypeDeclarationSyntax)
        {
            Unsupported("nested types", type.Identifier.GetLocation());
            return false;
        }

        return CheckModifiers("delegate", type.Modifiers, Accessibility);
    }

    private bool VisitType(string what, BaseTypeDeclarationSyntax type, FrozenSet<SyntaxKind> modifiers)
    {
        if (type.Parent is BaseTypeDeclarationSyntax)
        {
            Unsupported("nested types", type.Identifier.GetLocation());
            return false;
        }

        if (!CheckModifiers(what, type.Modifiers, modifiers))
        {
            return false;
        }

        if (type is TypeDeclarationSyntax { BaseList.Types: var implemented }
            && implemented.Select(b => model.GetTypeInfo(b.Type).Type).OfType<INamedTypeSymbol>().FirstOrDefault(i => StandardLibrary.IsInterfaceForThreads(i) && i.IsGenericType && SubsetTypes.IsResource(i.TypeArguments[0]) && !SubsetTypes.IsInterface(i)) is { } invalid)
        {
            Unsupported(
                $"type argument '{invalid.TypeArguments[0].ToDisplayString()}' of '{invalid.Name}'; of all resources, threads can only share a 'Listener', and only as the type argument of 'IWork'",
                type.Identifier.GetLocation());
            return false;
        }

        if (type is TypeDeclarationSyntax { BaseList.Types: var contracts }
            && contracts.Select(b => model.GetTypeInfo(b.Type).Type).OfType<INamedTypeSymbol>().FirstOrDefault(i => StandardLibrary.IsInterfaceForThreads(i) && i.IsGenericType && SmallTypes.KindOf(i.TypeArguments[0]) is not (TupleKind.None or TupleKind.Default)) is { } ofTuple)
        {
            Unsupported($"type '{ofTuple.ToMinimalDisplayString(model, type.SpanStart)}'{SubsetTypes.ReasonOf(ofTuple.TypeArguments[0])}", type.Identifier.GetLocation());
            return false;
        }

        if (type is TypeDeclarationSyntax { BaseList: { } bases }
            && (type is not (ClassDeclarationSyntax or StructDeclarationSyntax or RecordDeclarationSyntax) || !bases.Types.All(b => SubsetTypes.CanImplement(model.GetDeclaredSymbol(type)!, model.GetTypeInfo(b.Type).Type))))
        {
            Unsupported(
                type is InterfaceDeclarationSyntax ? "an interface that extends others"
                    : type is UnionDeclarationSyntax ? "a union that implements an interface"
                    : type is StructDeclarationSyntax && bases.Types.Any(b => model.GetTypeInfo(b.Type).Type?.SpecialType == SpecialType.System_IDisposable) ? "'IDisposable' for a struct, because each copy of it could be disposed; use a class"
                    : "base classes and interfaces other than those of the program, 'IDisposable', 'IEnumerable<T>' and 'IEnumerator<T>', and 'IComparable<T>' and 'IEquatable<T>' for the type itself",
                bases.GetLocation());
            return false;
        }

        return true;
    }

    /// <summary>The primary constructor of a record is a part of what it generates, see ADR-0048.</summary>
    private bool VisitRecordStruct(RecordDeclarationSyntax type)
    {
        if (!VisitType("record struct", type, StructModifiers))
        {
            return false;
        }

        if (type.ParameterList?.Parameters.SelectMany(p => p.Modifiers).FirstOrDefault() is { RawKind: not 0 } modifier)
        {
            Unsupported($"modifier '{modifier.ValueText}' of a positional member", modifier.GetLocation());
            return false;
        }

        return true;
    }

    /// <summary>The contract of an interface method, see ADR-0034. Everywhere else the compiler sees the code.</summary>
    private bool VisitAttributes(AttributeListSyntax attributes)
    {
        bool isPure = attributes.Target is null && attributes.Attributes.All(a => a.ArgumentList is null && MethodEffects.IsPure(model.GetTypeInfo(a).Type));
        if (isPure && attributes.Parent is MethodDeclarationSyntax { Parent: InterfaceDeclarationSyntax })
        {
            return true;
        }

        Unsupported(
            isPure && attributes.Parent is MethodDeclarationSyntax
                ? "'[Pure]' on a method with code; it belongs on the method of the interface"
                : "an attribute other than '[Pure]' on a method of an interface",
            attributes.GetLocation());
        return false;
    }

    private bool VisitClass(ClassDeclarationSyntax type)
    {
        if (!VisitType("class", type, ClassModifiers))
        {
            return false;
        }

        if (!type.Modifiers.Any(SyntaxKind.StaticKeyword) && !type.Modifiers.Any(SyntaxKind.SealedKeyword))
        {
            Unsupported("a class that is neither static nor sealed; write 'sealed class'", type.Identifier.GetLocation());
            return false;
        }

        return true;
    }

    /// <summary>A method can return a reference, see ADR-0025. Classes of the library replace <c>ToString</c>, as those of .NET do.</summary>
    private bool VisitMethod(MethodDeclarationSyntax method)
    {
        if (model.GetDeclaredSymbol(method) is { } symbol && (Comparisons.IsHash(symbol) || Comparisons.IsUnusedEquals(symbol)) && !Comparisons.CanReplace(symbol))
        {
            Unsupported($"'{symbol.Name}' in a type without 'IEquatable<{symbol.ContainingType.Name}>', which is what SafeSharp compares with; implement that as well", method.Identifier.GetLocation());
            return false;
        }

        if (method.ExplicitInterfaceSpecifier is not null && model.GetDeclaredSymbol(method) is { } other && Sequences.IsOtherMoveNext(other))
        {
            bool hasPublic = other.ContainingType.GetMembers("MoveNext").Any(m => m is IMethodSymbol { Parameters.IsEmpty: true, DeclaredAccessibility: Microsoft.CodeAnalysis.Accessibility.Public });
            Unsupported($"an explicit 'IEnumerator.MoveNext', because a loop over an 'IEnumerable<T>' would call it, and a loop over the type a public 'MoveNext()'; {(hasPublic ? "delete it" : "make it public")}", method.Identifier.GetLocation());
            return false;
        }

        return !IsUnused(method) && CheckModifiers(
            "method", method.Modifiers.Where(m => !IsSupportedOverride(m)), method.Parent is InterfaceDeclarationSyntax ? InterfaceMethodModifiers : MethodModifiers);
    }

    private bool IsSupportedOverride(SyntaxToken token) =>
        token.Parent is MethodDeclarationSyntax method && model.GetDeclaredSymbol(method) is { } symbol
            && ((token.IsKind(SyntaxKind.OverrideKeyword) && StandardLibrary.IsTextOf(symbol))
                || ((token.IsKind(SyntaxKind.OverrideKeyword) || token.IsKind(SyntaxKind.SealedKeyword)) && Comparisons.IsHash(symbol)));

    /// <summary>Whether a part of the source does not belong to the program, see <see cref="Comparisons.IsUnusedEquals"/>.</summary>
    private bool IsUnused(SyntaxNode node) => (node is MethodDeclarationSyntax { ExplicitInterfaceSpecifier: not null } or PropertyDeclarationSyntax { ExplicitInterfaceSpecifier: not null } && Sequences.IsUnused(model.GetDeclaredSymbol(node)!)) || node is MethodDeclarationSyntax { Identifier.ValueText: "Equals" } method && model.GetDeclaredSymbol(method) is { } symbol && Comparisons.IsUnusedEquals(symbol);

    private bool VisitConstructor(ConstructorDeclarationSyntax constructor)
    {
        if (constructor.Initializer is { } initializer)
        {
            Unsupported("a call to another constructor", initializer.GetLocation());
            return false;
        }

        return CheckModifiers("constructor", constructor.Modifiers, Accessibility);
    }

    /// <summary>A property or indexer can return a reference, see ADR-0025. C# then allows only a get accessor.</summary>
    private bool VisitProperty(BasePropertyDeclarationSyntax property)
    {
        if (IsUnused(property))
        {
            return false;
        }

        if (!CheckModifiers("property", property.Modifiers, property is PropertyDeclarationSyntax && SpanTypes.HasForm(model.GetTypeInfo(property.Type).Type) ? MethodModifiers : PropertyModifiers))
        {
            return false;
        }

        // C# 14 lets one accessor be automatic and another have a body, which then share a backing field that only the
        // keyword field names (ADR-0020). Before, either all accessors had bodies or none did.
        if (property.AccessorList is { Accessors: var accessors }
            && accessors.Any(HasBody) && !accessors.All(HasBody))
        {
            Unsupported("properties that mix automatic and written accessors", property.AccessorList.GetLocation());
            return false;
        }

        return true;

        static bool HasBody(AccessorDeclarationSyntax accessor) => accessor.Body is not null || accessor.ExpressionBody is not null;
    }

    /// <summary>
    /// Only static operators, as in C# 12. C# 14 added instance operators: compound assignment such as
    /// <c>void operator +=(int x)</c>, and <c>++</c> and <c>--</c> that change their operand (ADR-0020). Their uses are
    /// rejected too, but the declaration is rejected by itself, so that no accepted program contains one.
    /// </summary>
    private bool VisitOperator(OperatorDeclarationSyntax @operator)
    {
        if (!CheckModifiers("operator", @operator.Modifiers, MethodModifiers))
        {
            return false;
        }

        if (!@operator.Modifiers.Any(SyntaxKind.StaticKeyword))
        {
            Unsupported("instance operators", @operator.OperatorToken.GetLocation());
            return false;
        }

        return true;
    }

    private bool CheckModifiers(string what, IEnumerable<SyntaxToken> modifiers, FrozenSet<SyntaxKind> allowed)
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

    private bool VisitPredefinedType(PredefinedTypeSyntax type)
    {
        if (AllowedTokens.Contains(type.Keyword.Kind()))
        {
            return true;
        }

        Unsupported($"type '{type.Keyword.ValueText}'", type.GetLocation());
        return false;
    }

    private bool VisitNullableType(NullableTypeSyntax type)
    {
        var symbol = model.GetTypeInfo(type).Type;
        if (SubsetTypes.IsOwner(symbol) || SubsetTypes.IsCounted(symbol) || SubsetTypes.HasDefault(symbol))
        {
            return true;
        }

        if (IsSupportedInside(type.ElementType) && (symbol is ITypeParameterSymbol || !SubsetTypes.HasUnsupportedParameter(symbol)))
        {
            Unsupported($"type '{type}'{ReasonOfNullable(symbol)}", type.GetLocation());
        }

        return false;
    }

    /// <summary>Why a type with '?' is not supported. A class or an array could be nullable, so then something else is wrong.</summary>
    private static string ReasonOfNullable(ITypeSymbol? type)
    {
        string reason = SubsetTypes.ReasonOf(type);
        return type switch
        {
            { TypeKind: TypeKind.Delegate } => "; a delegate cannot be null",
            IArrayTypeSymbol { IsSZArray: false } => "; an array can only have one dimension",
            IArrayTypeSymbol array => reason.Length > 0 ? reason : $", because '{array.ElementType.ToDisplayString()}' is not supported as the type of its elements",
            INamedTypeSymbol { TypeKind: TypeKind.Class } named when !named.DeclaringSyntaxReferences.IsEmpty => $", because the class '{named.Name}' is not supported in the form in which it is declared; see the error there",
            INamedTypeSymbol { TypeKind: TypeKind.Class } named when StandardLibrary.FindClass(named) is null => $", because the class '{named.Name}' is not one of the .NET library that SafeSharp supports",
            _ => $"; only a class, a string, an array, a type parameter, or a value that is copied can be nullable{reason}",
        };
    }

    private bool VisitTupleType(TupleTypeSyntax type)
    {
        var symbol = model.GetTypeInfo(type).Type;
        if (!SubsetTypes.IsValue(symbol) && type.Elements.All(IsSupportedInside) && !SubsetTypes.HasUnsupportedParameter(symbol))
        {
            Unsupported($"type '{type}'{SubsetTypes.ReasonOf(symbol)}", type.GetLocation());
        }

        return SubsetTypes.IsValue(symbol);
    }

    /// <summary>A new array has null in every element, so an array of objects needs '?' on its element type, see ADR-0026.</summary>
    /// <param name="syntax">The type, or an array creation without one.</param>
    private bool VisitArrayType(SyntaxNode syntax, ITypeSymbol? type)
    {
        if (!SubsetTypes.LacksQuestionMark(type))
        {
            return true;
        }

        var shown = syntax.Parent is ArrayCreationExpressionSyntax creation ? creation : syntax;
        string element = ProgramSymbols.NameOf(((IArrayTypeSymbol)type!).ElementType);
        sink.Error(
            DiagnosticCodes.MayBeNull,
            $"the elements of a new array are null, so the element type of an array of objects or arrays needs '?', as in '{element}?[]'",
            shown.GetLocation());
        return false;
    }

    /// <summary>
    /// Validates a part of a type before the type itself, so that the message is about the part if it is not supported.
    /// </summary>
    private bool IsSupportedInside(SyntaxNode part)
    {
        int known = sink.Count;
        Visit(part);
        return sink.Count == known;
    }

    private bool VisitGenericName(GenericNameSyntax name)
    {
        // The type of a static method that is called is not the type of an expression, so nothing else looks at it.
        if (model.GetSymbolInfo(name).Symbol is INamedTypeSymbol program && SubsetTypes.IsDeclaredHere(program))
        {
            if (!IsSupportedInside(name.TypeArgumentList))
            {
                return false;
            }

            if (SubsetTypes.FindUnsupportedArgument(program) is not { } argument)
            {
                if (SubsetTypes.FindOtherConstraint(model.Compilation, program) is { } different)
                {
                    sink.OtherConstraint(different, name.GetLocation());
                }
            }
            else if (!SubsetTypes.HasUnsupportedParameter(argument))
            {
                Unsupported($"type argument '{argument.ToDisplayString()}'{SubsetTypes.ReasonOf(argument)}", name.GetLocation());
            }

            return false;
        }

        var type = model.GetTypeInfo(name).Type;
        if ((StandardLibrary.FindClass(type) ?? StandardLibrary.FindStruct(type)) is not { } implementation)
        {
            return true;
        }

        if (SubsetTypes.HasTooComplexKeys(implementation))
        {
            sink.Error(
                DiagnosticCodes.ProgramTooComplex,
                $"the keys of '{name}' consist of more than {ProgramSymbols.MaxInstances} types",
                name.GetLocation());
            return false;
        }

        if (SubsetTypes.IsValue(type))
        {
            return true;
        }

        if (IsSupportedInside(name.TypeArgumentList) && !SubsetTypes.HasUnsupportedParameter(type))
        {
            string reason = implementation.TypeKind == TypeKind.Struct && implementation.ContainingNamespace.Name == "SafeSharp" ? ReasonOfContent(implementation)
                : SubsetTypes.ReasonOf(type) is { Length: > 0 } moved ? moved
                : "; " + (!SubsetTypes.HasSupportedKeys(implementation) ? ReasonOfKey(implementation)
                : implementation.TypeKind == TypeKind.Struct ? "the type arguments of a struct must be numbers, bools, chars, enums, KeyValuePairs or structs of the program"
                : implementation.Name == "Shared" ? "a shared object must be a number, bool, char, enum, string, struct, class of the program, collection or array, and nothing that 'using' closes"
                : "the elements of a collection must be numbers, bools, chars, enums, strings, KeyValuePairs without strings, structs or classes of the program, or collections or arrays of these");
            Unsupported($"type '{name}'{reason}", name.GetLocation());
        }

        return false;

        static string ReasonOfKey(INamedTypeSymbol type) => type.Name is "Dictionary" or "HashSet" ? Comparisons.WayOutForKey(type.TypeArguments[0])
            : $"'{(type.Name == "PriorityQueue" ? type.TypeArguments[1] : type.TypeArguments[0]).ToDisplayString()}' has no order; it must be a number, bool, char, enum, string or a type with 'IComparable<T>', and never null";

        // The first type argument that a result, an option or a case of one cannot have.
        static string ReasonOfContent(INamedTypeSymbol type)
        {
            var content = type.TypeArguments.FirstOrDefault(a => !SubsetTypes.CanBeContent(a));
            return content switch
            {
                ITypeParameterSymbol { Name: var name } => $" for a type parameter that can be an object; give '{name}' the constraint 'unmanaged', or write the method for one type",
                _ when SubsetTypes.ReasonOf(content) is { Length: > 0 } moved => moved,
                _ when SubsetTypes.IsLibraryStructWithText(content) => $"; '{ProgramSymbols.NameOf(content!)}' has no value to start with, so it cannot be the value or the error of a result or an option",
                _ when content?.TypeKind == TypeKind.Interface || SubsetTypes.IsResource(content) || (StandardLibrary.FindClass(content) is { } found && StandardLibrary.IsLock(found)) =>
                    "; the value and the error of a result or an option cannot be a file, a socket, a lock or an interface of .NET or SafeSharp.Core",
                _ => "; the value and the error of a result or an option must be numbers, bools, chars, enums, strings, arrays, collections or structs, unions or sealed classes of the program",
            };
        }
    }

    /// <summary>A reference is bound by its declaration, by a statement of its own, or by a return, see ADR-0025.</summary>
    private bool VisitRefExpression(RefExpressionSyntax reference)
    {
        if (reference.Parent is EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax { Parent.Parent: LocalDeclarationStatementSyntax or ForStatementSyntax } }
            or AssignmentExpressionSyntax { Parent: ExpressionStatementSyntax or ForStatementSyntax }
            or ReturnStatementSyntax
            or ArrowExpressionClauseSyntax)
        {
            return true;
        }

        Unsupported($"C# syntax '{reference.Kind()}' outside a reference declaration, assignment or return", reference.GetLocation());
        return false;
    }

    private bool VisitLocalDeclaration(LocalDeclarationStatementSyntax local)
    {
        if (!CheckModifiers("local", local.Modifiers, LocalModifiers))
        {
            return false;
        }

        if (!local.AwaitKeyword.IsKind(SyntaxKind.None))
        {
            Unsupported("'await using'", local.GetLocation());
            return false;
        }

        return true;
    }

    /// <summary>C# would close the value of an expression without giving it a name. Then nothing could use it.</summary>
    private bool VisitUsing(UsingStatementSyntax statement)
    {
        if (statement.Declaration is not null && statement.AwaitKeyword.IsKind(SyntaxKind.None))
        {
            return true;
        }

        Unsupported("'using' without a variable", statement.UsingKeyword.GetLocation());
        return false;
    }

    private bool VisitForEach(CommonForEachStatementSyntax loop)
    {
        if ((loop is not ForEachStatementSyntax { Type: RefTypeSyntax } || SpanTypes.HasForm(model.GetTypeInfo(loop.Expression).Type) || Sequences.FindOwn(model.GetTypeInfo(loop.Expression).Type) is not null) && loop.AwaitKeyword.IsKind(SyntaxKind.None))
        {
            return true;
        }

        Unsupported("this form of foreach", loop.ForEachKeyword.GetLocation());
        return false;
    }

    /// <summary>The official compiler makes a constant of it, and nothing evaluates what it names.</summary>
    private bool IsNameOf(InvocationExpressionSyntax invocation) =>
        invocation.Expression is IdentifierNameSyntax { Identifier.ValueText: "nameof" } && model.GetOperation(invocation) is INameOfOperation;

    private bool VisitInvocation(InvocationExpressionSyntax invocation)
    {
        if (SpanTypes.Find(model.GetSymbolInfo(invocation).Symbol as IMethodSymbol) is not null)
        {
            return true;
        }

        if (model.GetSymbolInfo(invocation).Symbol is IMethodSymbol { MethodKind: MethodKind.DelegateInvoke })
        {
            return true; // The operation shows what is called.
        }

        if (model.GetSymbolInfo(invocation).Symbol is not IMethodSymbol { MethodKind: MethodKind.Ordinary or MethodKind.LocalFunction or MethodKind.ReducedExtension } symbol
            || (symbol.MethodKind == MethodKind.ReducedExtension && !SubsetTypes.IsDeclaredHere(symbol)))
        {
            Unsupported(model.GetSymbolInfo(invocation).Symbol switch
            {
                IMethodSymbol { MethodKind: MethodKind.ReducedExtension } method when DiagnosticSink.IsOfLinq(method) => $"the LINQ method '{method.Name}'; write a loop",
                IMethodSymbol { MethodKind: MethodKind.ReducedExtension, Name: "GetValueOrDefault", ContainingType.DeclaringSyntaxReferences.IsEmpty: true } => "the extension method 'GetValueOrDefault'; use 'TryGetValue'",
                IMethodSymbol { MethodKind: MethodKind.ReducedExtension } method => $"the extension method '{method.Name}'{SpanTypes.WayOut(method)}",
                _ => "invocation of anything other than an ordinary method",
            }, invocation.GetLocation());
            return false;
        }

        var target = symbol.ReducedFrom ?? symbol;
        if (!SymbolEqualityComparer.Default.Equals(target.ContainingAssembly, model.Compilation.Assembly)
            && !StandardLibrary.IsInterfaceForThreads(target.ContainingType)
            && !Comparisons.IsInterface(target.ContainingType)
            && !Comparisons.IsOfTuple(target)
            && !PlatformMethods.IsVerified(target)
            && LendingMember.Find(target) is null
            && StandardLibrary.FindMethod(target) is null)
        {
            sink.UnverifiedCall(target, invocation.GetLocation());
            return false;
        }

        return true;
    }

    private void Unsupported(string what, Location location) => sink.Unsupported(what, location);
}
