namespace Regulae.Rql.Pipeline.Interpret
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using Regulae.Rql;
    using Regulae.Rql.Ast;
    using Regulae.Rql.Ast.Expressions;
    using Regulae.Rql.Ast.Segments;
    using Regulae.Rql.Ast.Statements;
    using Regulae.Rql.Runtime;
    using Regulae.Rql.Runtime.RuleManipulation;
    using Regulae.Rql.Runtime.Types;
    using Regulae.Rql.Tokens;

    internal class Interpreter : IInterpreter, IExpressionVisitor<Task<IRuntimeValue>>, ISegmentVisitor<Task<object>>, IStatementVisitor<Task<IResult>>
    {
        private readonly IRulesEngineAuthorizer authorizer;
        private readonly IReverseRqlBuilder reverseRqlBuilder;
        private readonly IRuntime runtime;
        private static readonly Dictionary<TokenType, RqlOperators> tokenToRqlOperatorMappings = new()
        {
            { TokenType.AND, RqlOperators.And },
            { TokenType.ASSIGN, RqlOperators.Assign },
            { TokenType.EQUAL, RqlOperators.Equals },
            { TokenType.GREATER_THAN, RqlOperators.GreaterThan },
            { TokenType.GREATER_THAN_OR_EQUAL, RqlOperators.GreaterThanOrEquals },
            { TokenType.IN, RqlOperators.In },
            { TokenType.LESS_THAN, RqlOperators.LesserThan },
            { TokenType.LESS_THAN_OR_EQUAL, RqlOperators.LesserThanOrEquals },
            { TokenType.MINUS, RqlOperators.Minus },
            { TokenType.NOT_EQUAL, RqlOperators.NotEquals },
            { TokenType.OR, RqlOperators.Or },
            { TokenType.PLUS, RqlOperators.Plus },
            { TokenType.SLASH, RqlOperators.Slash },
            { TokenType.STAR, RqlOperators.Star },
            { TokenType.XOR, RqlOperators.Xor },
        };

        public Interpreter(
            IRuntime runtime,
            IReverseRqlBuilder reverseRqlBuilder,
            IRulesEngineAuthorizer authorizer = null)
        {
            this.runtime = runtime;
            this.reverseRqlBuilder = reverseRqlBuilder;
            this.authorizer = authorizer;
        }

        public async Task<InterpretResult> InterpretAsync(IReadOnlyList<Statement> statements)
        {
            var interpretResult = new InterpretResult();
            foreach (var statement in statements)
            {
                try
                {
                    var statementResult = await statement.Accept(this).ConfigureAwait(false);
                    interpretResult.AddStatementResult(statementResult);
                }
                catch (InterpreterException ie)
                {
                    var errorStatementResult = new ErrorStatementResult(ie.Message, ie.Rql, ie.BeginPosition, ie.EndPosition);
                    interpretResult.AddStatementResult(errorStatementResult);
                    break;
                }
            }

            return interpretResult;
        }

        public Task<IRuntimeValue> VisitAssignmentExpression(AssignmentExpression assignmentExpression)
        {
            throw new NotSupportedException("To be supported on future release.");
        }

        public async Task<IRuntimeValue> VisitBinaryExpression(BinaryExpression binaryExpression)
        {
            try
            {
                var left = await binaryExpression.LeftExpression.Accept(this).ConfigureAwait(false);
                var right = await binaryExpression.RightExpression.Accept(this).ConfigureAwait(false);
                var rqlOperator = (RqlOperators)await binaryExpression.OperatorSegment.Accept(this).ConfigureAwait(false);
                return this.runtime.ApplyBinary(left, rqlOperator, right);
            }
            catch (RuntimeException ex)
            {
                throw this.CreateInterpreterException(ex.Message, binaryExpression);
            }
        }

        public async Task<object> VisitCardinalitySegment(CardinalitySegment expression) => await expression.CardinalityKeyword.Accept(this).ConfigureAwait(false);

        public async Task<object> VisitDatesIntervalSegment(DatesIntervalSegment datesIntervalSegment)
        {
            var sinceDate = (RqlDate)await datesIntervalSegment.SinceDate.Accept(this).ConfigureAwait(false);
            var untilDate = (RqlDate)await datesIntervalSegment.UntilDate.Accept(this).ConfigureAwait(false);
            return new Tuple<RqlDate, RqlDate>(sinceDate, untilDate);
        }

        public async Task<IResult> VisitExpressionStatement(ExpressionStatement expressionStatement)
        {
            var rql = this.reverseRqlBuilder.BuildRql(expressionStatement);
            var expressionResult = await expressionStatement.Expression.Accept(this).ConfigureAwait(false);
            return new ExpressionStatementResult(rql, expressionResult);
        }

        public Task<IRuntimeValue> VisitIdentifierExpression(IdentifierExpression identifierExpression)
            => Task.FromResult<IRuntimeValue>(new RqlString(identifierExpression.Identifier.UnescapedLexeme));

        public async Task<object> VisitInputConditionSegment(InputConditionSegment inputConditionExpression)
        {
            var conditionName = await this.HandleConditionNameAsync(inputConditionExpression.Left).ConfigureAwait(false);
            var conditionValue = await inputConditionExpression.Right.Accept(this).ConfigureAwait(false);
            return (conditionName, conditionValue.RuntimeValue);
        }

        public async Task<object> VisitInputConditionsSegment(InputConditionsSegment inputConditionsExpression)
        {
            var inputConditions = inputConditionsExpression.InputConditions;
            var inputConditionsLength = inputConditions.Length;
            var conditions = new Dictionary<string, object>(StringComparer.Ordinal);
            for (var i = 0; i < inputConditionsLength; i++)
            {
                (var conditionName, var conditionValue) = (ValueTuple<string, object>)await inputConditions[i].Accept(this).ConfigureAwait(false);
                conditions[conditionName] = conditionValue;
            }

            return conditions;
        }

        public Task<IRuntimeValue> VisitKeywordExpression(KeywordExpression keywordExpression)
            => Task.FromResult<IRuntimeValue>(new RqlString(keywordExpression.Keyword.Lexeme));

        public Task<IRuntimeValue> VisitLiteralExpression(LiteralExpression literalExpression)
        {
            return Task.FromResult<IRuntimeValue>(literalExpression.Type switch
            {
                LiteralType.Bool when literalExpression.Value is null => new RqlNothing(),
                LiteralType.Bool => new RqlBool((bool)literalExpression.Value),
                LiteralType.Decimal when literalExpression.Value is null => new RqlNothing(),
                LiteralType.Decimal => new RqlDecimal((decimal)literalExpression.Value),
                LiteralType.Integer when literalExpression.Value is null => new RqlNothing(),
                LiteralType.Integer => new RqlInteger((int)literalExpression.Value),
                LiteralType.String when literalExpression.Value is null => new RqlNothing(),
                LiteralType.String => new RqlString((string)literalExpression.Value),
                LiteralType.DateTime when literalExpression.Value is null => new RqlNothing(),
                LiteralType.DateTime => new RqlDate(((DateTime)literalExpression.Value).ToUniversalTime()),
                LiteralType.Undefined => new RqlNothing(),
                _ when literalExpression.Value is null => new RqlNothing(),
                _ => throw new NotSupportedException($"Literal with type '{literalExpression.Type}' is not supported."),
            });
        }

        public async Task<object> VisitMatchDateSegment(MatchDateSegment matchDateSegment)
            => await matchDateSegment.MatchDate.Accept(this).ConfigureAwait(false);

        public async Task<IRuntimeValue> VisitMatchExpression(MatchExpression matchExpression)
        {
            try
            {
                var cardinality = (RqlString)await matchExpression.Cardinality.Accept(this).ConfigureAwait(false);
                var ruleset = (RqlString)await matchExpression.Ruleset.Accept(this).ConfigureAwait(false);
                var matchDate = (RqlDate)await matchExpression.MatchDate.Accept(this).ConfigureAwait(false);
                var inputConditions = await matchExpression.InputConditions.Accept(this).ConfigureAwait(false);
                var conditions = inputConditions is null
                    ? new Dictionary<string, object>(StringComparer.Ordinal)
                    : (IDictionary<string, object>)inputConditions;
                var matchCardinality = string.Equals(cardinality.Value, "ONE", StringComparison.OrdinalIgnoreCase)
                    ? MatchCardinality.One
                    : MatchCardinality.All;
                await this.EnsureAuthorizedAsync(RulesEngineOperations.MatchRules, ruleset.Value, "match rules on", matchExpression).ConfigureAwait(false);
                var matchRulesArgs = new MatchRulesArgs
                {
                    Conditions = conditions,
                    MatchCardinality = matchCardinality,
                    MatchDate = matchDate,
                    Ruleset = ruleset,
                };

                return await this.runtime.MatchRulesAsync(matchRulesArgs).ConfigureAwait(false);
            }
            catch (RuntimeException ex)
            {
                throw this.CreateInterpreterException(ex.Message, matchExpression);
            }
        }

        public async Task<IRuntimeValue> VisitNewArrayExpression(NewArrayExpression newArrayExpression)
        {
            var sizeValue = await newArrayExpression.Size.Accept(this).ConfigureAwait(false);
            var size = sizeValue is RqlInteger integer ? integer.Value : newArrayExpression.Values.Length;
            var hasArrayInitializer = newArrayExpression.Values.Length > 0;
            var rqlArray = new RqlArray(size, !hasArrayInitializer);

            if (hasArrayInitializer)
            {
                for (var i = 0; i < size; i++)
                {
                    var value = await newArrayExpression.Values[i].Accept(this).ConfigureAwait(false);
                    rqlArray.Value[i] = new RqlAny(value);
                }
            }

            return rqlArray;
        }

        public async Task<IRuntimeValue> VisitNewObjectExpression(NewObjectExpression newObjectExpression)
        {
            var rqlObject = new RqlObject();
            var propertyAssignments = newObjectExpression.PropertyAssignments;
            for (var i = 0; i < propertyAssignments.Length; i++)
            {
                var assignment = (AssignmentExpression)propertyAssignments[i];
                var left = (RqlString)await assignment.Left.Accept(this).ConfigureAwait(false);
                var right = await assignment.Right.Accept(this).ConfigureAwait(false);
                rqlObject.SetPropertyValue(left, new RqlAny(right));
            }

            return rqlObject;
        }

        public Task<IRuntimeValue> VisitNoneExpression(NoneExpression noneExpression) => Task.FromResult<IRuntimeValue>(new RqlNothing());

        public Task<object> VisitNoneSegment(NoneSegment noneSegment) => Task.FromResult<object>(null!);

        public Task<IResult> VisitNoneStatement(NoneStatement statement) => Task.FromResult<IResult>(new ExpressionStatementResult(string.Empty, new RqlNothing()));

        public Task<object> VisitOperatorSegment(OperatorSegment operatorExpression)
        {
            if (!tokenToRqlOperatorMappings.TryGetValue(operatorExpression.Tokens[0].Type, out var resultOperator))
            {
                switch (operatorExpression.Tokens[0].Type)
                {
                    case TokenType.NOT:
                        if (operatorExpression.Tokens.Length > 1 && operatorExpression.Tokens[1].Type == TokenType.IN)
                        {
                            resultOperator = RqlOperators.NotIn;
                        }
                        break;

                    default:
                        ThrowNotSupportedException();
                        break;
                }
            }


            if (resultOperator == RqlOperators.None)
            {
                ThrowNotSupportedException();
            }

            return Task.FromResult<object>(resultOperator);

            void ThrowNotSupportedException()
            {
                var tokenTypes = operatorExpression.Tokens.Select(t => $"'{t.Type}'").Aggregate((t1, t2) => $"{t1}, {t2}");
                throw new NotSupportedException($"The tokens with types [{tokenTypes}] are not supported as a valid operator.");
            }
        }

        public Task<IRuntimeValue> VisitPlaceholderExpression(PlaceholderExpression placeholderExpression)
            => Task.FromResult<IRuntimeValue>(new RqlString((string)placeholderExpression.Token.Literal));

        public async Task<object> VisitRulesetSegment(RulesetSegment rulesetSegment)
        {
            var rawValue = await rulesetSegment.RulesetName.Accept(this).ConfigureAwait(false);
            var value = RqlTypes.Any.IsAssignableTo(rawValue.Type) ? ((RqlAny)rawValue).Unwrap() : rawValue;
            if (!RqlTypes.String.IsAssignableTo(value.Type))
            {
                throw this.CreateInterpreterException($"Expected a ruleset value of type '{RqlTypes.String.Name}' but found '{value.Type.Name}' instead", rulesetSegment);
            }

            var rulesetName = (string)value.RuntimeValue;
            var rulesets = await this.runtime.GetRulesetsAsync().ConfigureAwait(false);
            var exists = rulesets.Value.Any(r => string.Equals(r.Unwrap<RqlRuleset>().Value.Name, rulesetName, StringComparison.Ordinal));
            if (this.authorizer is null)
            {
                if (!exists)
                {
                    throw this.CreateInterpreterException($"The ruleset '{rulesetName}' was not found", rulesetSegment);
                }
            }
            else if (!exists || !await this.authorizer.IsAuthorizedAsync(new RulesEngineAuthorizationContext(RulesEngineOperations.ListRulesets, rulesetName)).ConfigureAwait(false))
            {
                // Same message for missing and hidden rulesets, so that existence is not revealed.
                throw this.CreateInterpreterException($"The ruleset '{rulesetName}' was not found or you don't have permission to see it", rulesetSegment);
            }

            return (RqlString)value;
        }

        public async Task<IRuntimeValue> VisitSearchExpression(SearchExpression searchExpression)
        {
            try
            {
                var ruleset = (RqlString)await searchExpression.Ruleset.Accept(this).ConfigureAwait(false);
                (var sinceDate, var untilDate) = (Tuple<RqlDate, RqlDate>)await searchExpression.DatesInterval.Accept(this).ConfigureAwait(false);
                var conditions = (IDictionary<string, object>)await searchExpression.InputConditions.Accept(this).ConfigureAwait(false);
                await this.EnsureAuthorizedAsync(RulesEngineOperations.SearchRules, ruleset.Value, "search rules on", searchExpression).ConfigureAwait(false);
                var searchRulesArgs = new SearchRulesArgs
                {
                    Conditions = conditions ?? new Dictionary<string, object>(StringComparer.Ordinal),
                    Ruleset = ruleset,
                    DateBegin = sinceDate,
                    DateEnd = untilDate,
                };

                return await this.runtime.SearchRulesAsync(searchRulesArgs).ConfigureAwait(false);
            }
            catch (RuntimeException ex)
            {
                throw this.CreateInterpreterException(ex.Message, searchExpression);
            }
        }

        public async Task<IRuntimeValue> VisitUnaryExpression(UnaryExpression unaryExpression)
        {
            try
            {
                var @operator = unaryExpression.Operator.Lexeme is "-" ? RqlOperators.Minus : RqlOperators.None;
                var right = await unaryExpression.Right.Accept(this).ConfigureAwait(false);
                return this.runtime.ApplyUnary(right, @operator);
            }
            catch (RuntimeException re)
            {
                throw this.CreateInterpreterException(re.Errors, unaryExpression);
            }
        }

        private Exception CreateInterpreterException(IEnumerable<string> errors, IAstElement astElement)
        {
            var rql = this.reverseRqlBuilder.BuildRql(astElement);
            var separator = $"{Environment.NewLine}\t - ";
            var errorsText = string.Join(separator, errors);
            return new InterpreterException(
                $"Errors have occurred while executing sentence:{separator}{errorsText}",
                rql,
                astElement.BeginPosition,
                astElement.EndPosition);
        }

        private Exception CreateInterpreterException(string error, IAstElement astElement)
        {
            return this.CreateInterpreterException(new[] { error }, astElement);
        }

        private async Task EnsureAuthorizedAsync(RulesEngineOperations operation, string ruleset, string operationDescription, IAstElement astElement)
        {
            if (this.authorizer is not null && !await this.authorizer.IsAuthorizedAsync(new RulesEngineAuthorizationContext(operation, ruleset)).ConfigureAwait(false))
            {
                throw this.CreateInterpreterException($"Access denied: you don't have permission to {operationDescription} ruleset '{ruleset}'", astElement);
            }
        }

        private async Task<string> HandleConditionNameAsync(Expression conditionExpression)
        {
            var conditionName = (RqlString)await conditionExpression.Accept(this).ConfigureAwait(false);
            return conditionName.Value;
        }
    }
}