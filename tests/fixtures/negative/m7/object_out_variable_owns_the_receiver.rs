#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
struct Node { Children: Vec<Box<Node>> }
fn node() -> Box<Node> { Box::new(Node { Children: Vec::new() }) }
fn Run() -> i32 {
    let mut top = Some(node());
    let s = &mut top.as_mut().unwrap().Children;
    let r = &mut top;
    *r = s.pop();
    return 0;
}
fn main() { std::process::exit(Run()); }
