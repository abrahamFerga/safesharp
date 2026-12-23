#![allow(unused, non_snake_case)]
use std::collections::*;
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn Consume(i: Box<Item>) {}
fn Give(i: &mut Option<Box<Item>>) {
    *i = Some(item(1));
    Consume((*i).unwrap());
}
fn Run() -> i32 {
    let mut i = None;
    Give(&mut i);
    return if i.is_none() { 0 } else { 1 };
}
fn main() { std::process::exit(Run()); }
