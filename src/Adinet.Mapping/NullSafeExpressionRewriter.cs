using System.Linq.Expressions;

namespace AutoMapper;

internal sealed class ParameterReplaceVisitor(ParameterExpression sourceParameter, Expression replacement)
    : ExpressionVisitor
{
    protected override Expression VisitParameter(ParameterExpression node) =>
        node == sourceParameter ? replacement : base.VisitParameter(node);
}

internal sealed class NullSafeExpressionRewriter(Expression rootNonNullExpression) : ExpressionVisitor
{
    protected override Expression VisitBinary(BinaryExpression node)
    {
        if ((node.NodeType == ExpressionType.Equal || node.NodeType == ExpressionType.NotEqual) &&
            (IsNullConstant(node.Left) || IsNullConstant(node.Right)))
        {
            return node;
        }

        if (node.NodeType == ExpressionType.ArrayIndex)
        {
            var array = Visit(node.Left)!;
            var index = Visit(node.Right)!;
            if (!array.Type.IsValueType && !ReferenceEquals(array, rootNonNullExpression))
            {
                var tmp = Expression.Variable(array.Type, "arr");
                var access = Expression.ArrayIndex(tmp, index);
                return Expression.Block(
                    [tmp],
                    Expression.Assign(tmp, array),
                    Expression.Condition(
                        Expression.Equal(tmp, Expression.Constant(null, tmp.Type)),
                        Expression.Default(node.Type),
                        access));
            }
            return node.Update(array, node.Conversion, index);
        }

        return base.VisitBinary(node);
    }

    protected override Expression VisitMember(MemberExpression node)
    {
        if (node.Expression is null)
            return base.VisitMember(node);

        var receiver = Visit(node.Expression)!;
        if (receiver.Type.IsValueType || ReferenceEquals(receiver, rootNonNullExpression) || IsNonNullConstant(receiver))
            return node.Update(receiver);

        var tmp = Expression.Variable(receiver.Type, "m");
        var memberAccess = node.Update(tmp);
        var fallback = Expression.Default(node.Type);
        return Expression.Block(
            [tmp],
            Expression.Assign(tmp, receiver),
            Expression.Condition(
                Expression.Equal(tmp, Expression.Constant(null, tmp.Type)),
                fallback,
                memberAccess));
    }

    protected override Expression VisitMethodCall(MethodCallExpression node)
    {
        var args = Visit(node.Arguments);
        if (node.Object is null)
            return node.Update(null, args);

        var receiver = Visit(node.Object)!;
        if (receiver.Type.IsValueType || ReferenceEquals(receiver, rootNonNullExpression) || IsNonNullConstant(receiver))
            return node.Update(receiver, args);

        var tmp = Expression.Variable(receiver.Type, "c");
        var call = node.Update(tmp, args);
        if (node.Type == typeof(void))
        {
            return Expression.Block(
                [tmp],
                Expression.Assign(tmp, receiver),
                Expression.IfThen(
                    Expression.NotEqual(tmp, Expression.Constant(null, tmp.Type)),
                    call));
        }

        return Expression.Block(
            [tmp],
            Expression.Assign(tmp, receiver),
            Expression.Condition(
                Expression.Equal(tmp, Expression.Constant(null, tmp.Type)),
                Expression.Default(node.Type),
                call));
    }

    private static bool IsNullConstant(Expression expr) =>
        expr is ConstantExpression { Value: null };

    private static bool IsNonNullConstant(Expression expr) =>
        expr is ConstantExpression { Value: not null };
}
