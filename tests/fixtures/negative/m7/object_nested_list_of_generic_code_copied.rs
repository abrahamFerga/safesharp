#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Twice<T>(value: T) -> Vec<T> {
    let mut list = Vec::new();
    list.push(value);
    list.insert(0, value);
    return list;
}
fn Run() -> i32 {
    let rows = Twice(vec![1]);
    return rows.len() as i32;
}
fn main() { std::process::exit(Run()); }
