#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn First<'a>() -> &'a Item {
    let list = vec![item(1)];
    return &list[0];
}
fn Run() -> i32 {
    return First().Value;
}
fn main() { std::process::exit(Run()); }
