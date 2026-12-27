#![allow(unused, non_snake_case)]
use std::process::exit;
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
type R = Result<Box<Node>, i32>;
struct Holder { Content: R }
impl Holder {
    fn Reset(&mut self) -> i32 { self.Content = Err(5); 1 }
    fn Take(&mut self) -> Box<Node> { std::mem::replace(&mut self.Content, Err(1)).unwrap() }
}
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn holder(value: i32) -> Box<Holder> { Box::new(Holder { Content: Ok(boxed(value)) }) }
fn Make(value: i32) -> R { if value < 0 { return Err(value); } Ok(boxed(value)) }
fn Reset(result: &mut R) -> i32 { *result = Err(5); 1 }
fn Use(node: Box<Node>) -> i32 { node.Value }
fn Two(a: i32, b: i32) -> i32 { a * 100 + b }
fn Best(first: R, second: R) -> R {
    if let Ok(a) = first { if let Ok(b) = second { if a.Value > b.Value { return Ok(a); } return Ok(b); } }
    first
}
fn main() {
    exit(if Best(Make(3), Make(-5)).is_ok() { 1 } else { 0 });
}
