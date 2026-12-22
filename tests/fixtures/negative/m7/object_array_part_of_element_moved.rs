#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn Length(n: Option<Box<Node>>) -> i32 { match n { None => 0, Some(n) => 1 + Length(n.Next) } }
fn Run() -> i32 {
    let mut a: Box<[Option<Box<Node>>]> = Box::new([Some(Box::new(Node { Value: 1, Next: Some(Box::new(Node { Value: 2, Next: None })) }))]);
    return Length(a[0].as_mut().unwrap().Next);
}
fn main() { std::process::exit(Run()); }
