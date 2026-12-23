#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut jagged: Vec<Option<Vec<i32>>> = vec![None, None];
    jagged[0] = Some(vec![0]);
    return jagged[0][0];
}
fn main() { std::process::exit(Run()); }
