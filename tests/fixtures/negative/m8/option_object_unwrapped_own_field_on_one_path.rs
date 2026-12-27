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
struct Cell { content: Option<Box<Node>> }
impl Cell { fn Take(&mut self, clear: bool) -> Box<Node> { let node = self.content.unwrap(); if clear { self.content = None; } node } }
fn main() {
    let mut cell = Cell { content: Some(boxed(3)) };
    exit(cell.Take(true).Value);
}
