#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut queue = VecDeque::from([item(1)]);
    let mut list: Vec<Box<Item>> = Vec::new();
    for i in &queue {
        list.push(*i);
    }
    return list.len() as i32;
}
fn main() { std::process::exit(Run()); }
