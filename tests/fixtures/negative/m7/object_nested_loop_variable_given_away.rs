#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Run() -> i32 {
    let mut rows = vec![vec![1, 2], vec![3]];
    let mut other: Vec<Vec<i32>> = Vec::new();
    for row in &rows {
        other.push(*row);
    }
    return other.len() as i32;
}
fn main() { std::process::exit(Run()); }
