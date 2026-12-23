#![allow(unused, non_snake_case)]
struct Item { Value: i32 }
fn item(value: i32) -> Box<Item> { Box::new(Item { Value: value }) }
fn Drop<T>(value: T) { }
fn Use<T>(value: T, first: bool) { if first { Drop(value); } Drop(value); }
fn main() { Use(1, true); }
