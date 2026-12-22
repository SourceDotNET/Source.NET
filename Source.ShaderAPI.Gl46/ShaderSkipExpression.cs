namespace Source.ShaderAPI.Gl46;

internal enum SkipExprOp
{
	Constant,
	Variable,
	Negate,
	And,
	Or,
	Eq,
	Neq,
	G,
	Ge,
	L,
	Le
}

internal sealed class SkipExpr(SkipExprOp op, int value = 0, SkipExpr? x = null)
{
	public SkipExpr? X = x;
	public SkipExpr? Y;

	public int Priority => op switch {
		SkipExprOp.And => 1,
		SkipExprOp.Or => 2,
		_ => 0
	};

	public int Evaluate(ReadOnlySpan<int> variables) => op switch {
		SkipExprOp.Constant => value,
		SkipExprOp.Variable => value >= 0 ? variables[value] : 0,
		SkipExprOp.Negate => X!.Evaluate(variables) == 0 ? 1 : 0,
		SkipExprOp.And => X!.Evaluate(variables) != 0 && Y!.Evaluate(variables) != 0 ? 1 : 0,
		SkipExprOp.Or => X!.Evaluate(variables) != 0 || Y!.Evaluate(variables) != 0 ? 1 : 0,
		SkipExprOp.Eq => X!.Evaluate(variables) == Y!.Evaluate(variables) ? 1 : 0,
		SkipExprOp.Neq => X!.Evaluate(variables) != Y!.Evaluate(variables) ? 1 : 0,
		SkipExprOp.G => X!.Evaluate(variables) > Y!.Evaluate(variables) ? 1 : 0,
		SkipExprOp.Ge => X!.Evaluate(variables) >= Y!.Evaluate(variables) ? 1 : 0,
		SkipExprOp.L => X!.Evaluate(variables) < Y!.Evaluate(variables) ? 1 : 0,
		SkipExprOp.Le => X!.Evaluate(variables) <= Y!.Evaluate(variables) ? 1 : 0,
		_ => 0
	};
}

internal ref struct SkipExprParser(ReadOnlySpan<char> expression, List<ShaderCombo> statics, List<ShaderCombo> dynamics)
{
	ReadOnlySpan<char> text = expression;

	public SkipExpr? Parse() {
		SkipExpr? root = ParseTopLevel();
		return text.IsEmpty ? root : null;
	}

	private SkipExpr? ParseTopLevel() {
		Stack<SkipExpr> stack = [];
		SkipExpr? first = ParseInternal();
		if (first == null)
			return null;

		SkipExpr root = first;
		while (true) {
			text = text.TrimStart();
			if (text.IsEmpty || text[0] == ')')
				return root;

			if (!ParseOperator(out SkipExprOp op))
				return null;

			SkipExpr binary = new(op) { Y = ParseInternal() };
			if (binary.Y == null)
				return null;

			while (stack.Count > 0 && binary.Priority > stack.Peek().Priority)
				stack.Pop();

			if (stack.Count > 0) {
				SkipExpr stickTo = stack.Peek();
				binary.X = stickTo.Y;
				stickTo.Y = binary;
			}
			else {
				binary.X = root;
				root = binary;
			}

			stack.Push(binary);
		}
	}

	private bool ParseOperator(out SkipExprOp op) {
		ReadOnlySpan<char> token = text[..Math.Min(2, text.Length)];
		(op, int length) = token switch {
			"&&" => (SkipExprOp.And, 2),
			"||" => (SkipExprOp.Or, 2),
			">=" => (SkipExprOp.Ge, 2),
			"<=" => (SkipExprOp.Le, 2),
			"==" => (SkipExprOp.Eq, 2),
			"!=" => (SkipExprOp.Neq, 2),
			['>', ..] => (SkipExprOp.G, 1),
			['<', ..] => (SkipExprOp.L, 1),
			_ => (SkipExprOp.Constant, 0)
		};
		text = text[length..];
		return length > 0;
	}

	private SkipExpr? ParseInternal() {
		text = text.TrimStart();
		if (text.IsEmpty)
			return null;

		if (char.IsAsciiDigit(text[0])) {
			int length = 1;
			while (length < text.Length && char.IsAsciiDigit(text[length]))
				length++;

			int value = int.Parse(text[..length]);
			text = text[length..];
			return new(SkipExprOp.Constant, value);
		}

		if (text[0] == '(') {
			text = text[1..];
			SkipExpr? bracketed = ParseTopLevel();
			if (bracketed == null || text.IsEmpty)
				return null;

			text = text[1..];
			return bracketed;
		}

		if (text[0] == '$') {
			int length = 1;
			while (length < text.Length && (char.IsAsciiLetterOrDigit(text[length]) || text[length] == '_'))
				length++;

			int slot = GetVariableSlot(text[1..length]);
			text = text[length..];
			return new(SkipExprOp.Variable, slot);
		}

		if (text[0] == '!') {
			text = text[1..];
			SkipExpr? next = ParseInternal();
			return next == null ? null : new(SkipExprOp.Negate, x: next);
		}

		return null;
	}

	private readonly int GetVariableSlot(ReadOnlySpan<char> name) {
		for (int i = 0; i < statics.Count; i++) {
			if (name.SequenceEqual(statics[i].Name))
				return i;
		}
		for (int i = 0; i < dynamics.Count; i++) {
			if (name.SequenceEqual(dynamics[i].Name))
				return statics.Count + i;
		}
		return -1;
	}
}
