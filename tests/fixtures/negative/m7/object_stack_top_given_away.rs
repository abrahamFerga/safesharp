#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Read(item: Box<Item>) -> i32 { item.Value }
fn Run() -> i32 {
    let mut stack = vec![item(1)];
    let top = stack.last().unwrap();
    return Read(*top);
}
fn main() { std::process::exit(Run()); }
