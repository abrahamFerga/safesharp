#![allow(unused, non_snake_case)]
enum Expr { Number(Box<Number>), Sum(Box<Sum>), Negated(Box<Negated>) }
struct Number { Value: i32 }
struct Sum { Left: Expr, Right: Expr }
struct Negated { Inner: Expr }
fn number(value: i32) -> Expr { Expr::Number(Box::new(Number { Value: value })) }
fn sum(left: Expr, right: Expr) -> Expr { Expr::Sum(Box::new(Sum { Left: left, Right: right })) }
fn negated(inner: Expr) -> Expr { Expr::Negated(Box::new(Negated { Inner: inner })) }
fn Evaluate(e: &Expr) -> i32 {
    match e {
        Expr::Number(n) => n.Value,
        Expr::Sum(s) => Evaluate(&s.Left) + Evaluate(&s.Right),
        Expr::Negated(n) => -Evaluate(&n.Inner),
    }
}
fn Double(e: &mut Expr) {
    match e {
        Expr::Number(n) => n.Value *= 2,
        Expr::Sum(s) => { Double(&mut s.Left); Double(&mut s.Right); }
        Expr::Negated(n) => Double(&mut n.Inner),
    }
}
fn Simplify(e: Expr) -> Expr {
    if let Expr::Negated(outer) = e {
        let inner = Simplify(outer.Inner);
        if let Expr::Negated(second) = inner { return second.Inner; }
        return negated(inner);
    }
    if let Expr::Sum(s) = e {
        let left = Simplify(s.Left);
        let right = Simplify(s.Right);
        return sum(right, left);
    }
    e
}
fn main() {
    let mut tree = sum(number(2), negated(negated(number(5))));
    Double(&mut tree);
    print!("{}\r\n", Evaluate(&tree));
    tree = Simplify(tree);
    print!("{}\r\n", Evaluate(&tree));
    if let Expr::Sum(mut root) = tree {
        root.Left = number(1);
        Double(&mut root.Right);
        let old = root.Left;
        root.Left = root.Right;
        root.Right = old;
        tree = Expr::Sum(root);
        print!("{}\r\n", Evaluate(&tree));
    }
}
