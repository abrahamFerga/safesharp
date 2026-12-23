#![allow(unused, non_snake_case)]
struct Item { Id: i32, Value: i32 }
fn item(id: i32) -> Box<Item> { Box::new(Item { Id: id, Value: id * 10 }) }
fn ReplaceFirst(list: &mut Vec<Box<Item>>, id: i32) -> bool {
    let mut index = 0;
    for i in &*list {
        if i.Id == id { list[index] = item(id + 100); return true; }
        index += 1;
    }
    false
}
fn Run() -> i32 {
    let mut list = vec![item(1), item(2), item(3)];
    for i in &mut list {
        i.Value += 1;
        if i.Id == 2 { list.push(item(4)); break; }
    }
    println!("{}", list.len());
    println!("{}", ReplaceFirst(&mut list, 3));
    println!("{}", ReplaceFirst(&mut list, 3));
    let mut queue = std::collections::VecDeque::new();
    queue.push_back(item(5));
    for i in &queue {
        if i.Value == 50 { queue.clear(); break; }
    }
    for i in &list { println!("{}", i.Value); }
    return queue.len() as i32;
}
fn main() { std::process::exit(Run()); }
