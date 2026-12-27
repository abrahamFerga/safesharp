#![allow(unused, non_snake_case)]
enum Expression { Number(i32), Sum(Box<Sum>) }
struct Sum { Left: Expression, Right: Expression }
enum Problem { Wrong(u8), TooShort(&'static str) }
fn Parse(text: &[u8], start: usize) -> Result<Expression, Problem> {
    if start == text.len() { return Err(Problem::TooShort("a digit")); }
    let c = text[start];
    if !c.is_ascii_digit() { return Err(Problem::Wrong(c)); }
    let left = Expression::Number((c - b'0') as i32);
    if start + 1 == text.len() { return Ok(left); }
    if text[start + 1] != b'+' { return Err(Problem::Wrong(text[start + 1])); }
    let right = Parse(text, start + 2);
    let Ok(ok) = right else { return right; };
    Ok(Expression::Sum(Box::new(Sum { Left: left, Right: ok })))
}
fn Evaluate(expression: &Expression) -> i32 { match expression { Expression::Number(n) => *n, Expression::Sum(sum) => Evaluate(&sum.Left) + Evaluate(&sum.Right) } }
fn main() {
    let mut other = Parse(b"4+5", 0);
    if let Ok(ok) = &mut other { if let Expression::Sum(sum) = ok { sum.Left = Expression::Number(50); println!("{}", Evaluate(&sum.Left)); } }
    if let Ok(Expression::Sum(taken)) = other { println!("{}", Evaluate(&taken.Right)); }
}
