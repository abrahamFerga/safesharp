#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Count(list: Vec<Box<Item>>) -> i32 { list.len() as i32 }
fn Run() -> i32 {
    let mut list = vec![item(1), item(2)];
    let first = &list[0];
    let count = Count(list);
    return first.Value + count;
}
fn main() { std::process::exit(Run()); }
