namespace Regulae.Rql.Pipeline.Assist
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading.Tasks;
    using Regulae.Rql;
    using Regulae.Rql.Ast.Statements;
    using Regulae.Rql.Runtime;
    using Regulae.Rql.Tokens;

    internal class AssistEngine : IAssistEngine
    {
        private static readonly Regex suggestionBeginCharRegex = new Regex("^[a-zA-Z@].*$", RegexOptions.None, TimeSpan.FromSeconds(1));
        private readonly IRulesEngineAuthorizer authorizer;
        private readonly IRuntime runtime;

        public AssistEngine(IRuntime runtime, IRulesEngineAuthorizer authorizer = null)
        {
            this.runtime = runtime;
            this.authorizer = authorizer;
        }

        public async Task<IReadOnlyList<IAssistSuggestion>> ProcessAssistAsync(
            IReadOnlyList<Token> tokens,
            IReadOnlyList<Statement> statements,
            RqlSourcePosition position)
        {
            if (tokens.Count == 0)
            {
                return EmptyAssistSuggestions();
            }

            var token = FindTokenAtPosition(tokens, position);
            if (token == Token.None)
            {
                return EmptyAssistSuggestions();
            }

            if (!suggestionBeginCharRegex.IsMatch(token.UnescapedLexeme))
            {
                return EmptyAssistSuggestions();
            }

            var astAssistSuggestions = await AssistAstWalker.Create(this.runtime, position, this.authorizer)
                .ProvideAssistSuggestionsAsync(statements).ConfigureAwait(false);

            if (astAssistSuggestions.Length > 0 && token != Token.None)
            {
                return astAssistSuggestions.Where(s => IsAssistSuggestionCompatibleWithToken(s, token))
                    .ToArray();
            }

            return astAssistSuggestions;
        }

        private static IReadOnlyList<IAssistSuggestion> EmptyAssistSuggestions() => [];

        private static Token FindTokenAtPosition(IReadOnlyList<Token> tokens, RqlSourcePosition position)
        {
            foreach (var token in tokens)
            {
                if (token.BeginPosition <= position && token.EndPosition >= RqlSourcePosition.From(position.Line, position.Column - 1))
                {
                    return token;
                }
            }

            return Token.None;
        }

        private static bool IsAssistSuggestionCompatibleWithToken(IAssistSuggestion assistSuggestion, Token token)
        {
            return assistSuggestion.Lexeme.Replace("\"", "").StartsWith(token.Lexeme, StringComparison.OrdinalIgnoreCase);
        }
    }
}