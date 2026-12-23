#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut list = vec![item(1), item(2)];
    for i in &mut list {
        for other in &list { i.Value += other.Id; }
    }
    return list[0].Value;
}
fn main() { std::process::exit(Run()); }
