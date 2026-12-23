#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut stack = vec![item(1)];
    for i in &stack {
        let top = stack.pop();
    }
    return stack.len() as i32;
}
fn main() { std::process::exit(Run()); }
