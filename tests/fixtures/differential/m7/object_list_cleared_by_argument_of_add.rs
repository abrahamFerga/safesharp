#![allow(unused, non_snake_case)]
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn ClearAndCount(list: &mut Vec<Box<Item>>) -> Box<Item> { let count = list.len() as i32; list.clear(); item(count) }
fn Run() -> i32 {
    let mut list = vec![item(7), item(8), item(9)];
    let l = &mut list;
    let v = ClearAndCount(&mut list);
    l.push(v);
    println!("{}", list.len());
    return list[0].Id;
}
fn main() { std::process::exit(Run()); }
