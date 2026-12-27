#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
type R = Result<Box<Node>, i32>;
fn Make(value: i32) -> R { if value < 0 { Err(value) } else { Ok(boxed(value)) } }
fn Use(node: Box<Node>) -> i32 { node.Value }
fn NodeOf(result: R) -> Option<Box<Node>> { match result { Ok(ok) => Some(ok), Err(err) => { println!("error {}", err); None } } }
fn Or(result: R, other: i32) -> Box<Node> { if let Ok(ok) = result { return ok; } boxed(other) }
fn TakeLarge(result: R) -> i32 {
    if let Ok(ok) = &result { if ok.Value > 5 { if let Ok(taken) = result { return Use(taken) * 100; } return 0; } }
    if result.is_ok() { 1 } else { 0 }
}
fn main() {
    let mut list = Vec::new();
    for value in -1..3 { if let Ok(ok) = Make(value) { list.push(ok); } }
    println!("{} {} {}", list.len(), Or(Make(6), 1).Value, TakeLarge(Make(8)));
    println!("{}", NodeOf(Make(4)).is_some());
    let result = Make(3);
    let Ok(three) = result else { return; };
    let chain = Box::new(Node { Value: 30, Next: Some(three) });
    if let Ok(mut changed) = Make(3) { changed = boxed(9); println!("{}", changed.Value); }
}
